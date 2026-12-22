use std::cell::RefCell;
use std::io;
use std::rc::Rc;

use tokio::sync::{mpsc, oneshot};
use wasm_bindgen::JsCast;
use wasm_bindgen::prelude::*;
use web_sys::{BinaryType, CloseEvent, MessageEvent, WebSocket};

use super::{FrameReader, FrameWriter, NetError, Transport};
use crate::frame_codec::FrameCodec;
use crate::frame_kind::FrameKind;
use crate::runtime::BoxFuture;

type Messages = Rc<RefCell<Option<mpsc::UnboundedSender<Result<Vec<u8>, NetError>>>>>;

type OpenSender = Rc<RefCell<Option<oneshot::Sender<Result<(), NetError>>>>>;

struct BrowserSocket {
    socket: WebSocket,
    _opened: Closure<dyn FnMut()>,
    _received: Closure<dyn FnMut(MessageEvent)>,
    _closed: Closure<dyn FnMut(CloseEvent)>,
}

impl Drop for BrowserSocket {
    fn drop(&mut self) {
        self.socket.set_onopen(None);
        self.socket.set_onmessage(None);
        self.socket.set_onclose(None);
        let _ = self.socket.close();
    }
}

struct BrowserReader {
    messages: mpsc::UnboundedReceiver<Result<Vec<u8>, NetError>>,
    _socket: Rc<BrowserSocket>,
}

struct BrowserWriter {
    socket: Rc<BrowserSocket>,
}

impl FrameReader for BrowserReader {
    fn read_frame(&mut self) -> BoxFuture<'_, Result<(FrameKind, Vec<u8>), NetError>> {
        Box::pin(async move {
            match self.messages.recv().await {
                Some(Ok(message)) => FrameCodec::read_message(&message),
                Some(Err(error)) => Err(error),
                None => Err(NetError::Io(io::Error::new(
                    io::ErrorKind::UnexpectedEof,
                    "the WebSocket closed",
                ))),
            }
        })
    }
}

impl FrameWriter for BrowserWriter {
    fn write(&mut self, frame: Vec<u8>) -> BoxFuture<'_, Result<(), NetError>> {
        Box::pin(async move {
            self.socket.socket.send_with_u8_array(&frame).map_err(|_| {
                NetError::Io(io::Error::new(
                    io::ErrorKind::NotConnected,
                    "the WebSocket is not open",
                ))
            })
        })
    }

    fn shutdown_send(&mut self) -> BoxFuture<'_, ()> {
        Box::pin(async move {
            let _ = self.socket.socket.close();
        })
    }
}

fn describe(error: JsValue) -> NetError {
    let text = js_sys::Reflect::get(&error, &JsValue::from_str("message"))
        .ok()
        .and_then(|message| message.as_string())
        .or_else(|| error.as_string())
        .unwrap_or_else(|| "the WebSocket could not be created".to_string());
    NetError::Io(io::Error::other(text))
}

pub(crate) async fn connect_web_socket(url: &str) -> Result<Transport, NetError> {
    let socket = WebSocket::new(url).map_err(describe)?;
    socket.set_binary_type(BinaryType::Arraybuffer);
    let (open_sender, open_receiver) = oneshot::channel::<Result<(), NetError>>();
    let open: OpenSender = Rc::new(RefCell::new(Some(open_sender)));
    let (message_sender, message_receiver) = mpsc::unbounded_channel();
    let messages: Messages = Rc::new(RefCell::new(Some(message_sender)));

    let opening = open.clone();
    let opened = Closure::<dyn FnMut()>::new(move || {
        if let Some(sender) = opening.borrow_mut().take() {
            let _ = sender.send(Ok(()));
        }
    });
    let receiving = messages.clone();
    let received = Closure::<dyn FnMut(MessageEvent)>::new(move |event: MessageEvent| {
        if let Ok(buffer) = event.data().dyn_into::<js_sys::ArrayBuffer>()
            && let Some(sender) = receiving.borrow().as_ref()
        {
            let _ = sender.send(Ok(js_sys::Uint8Array::new(&buffer).to_vec()));
        }
    });
    let closing = messages.clone();
    let closed = Closure::<dyn FnMut(CloseEvent)>::new(move |event: CloseEvent| {
        let text = format!("the WebSocket closed (code {})", event.code());
        if let Some(sender) = open.borrow_mut().take() {
            let _ = sender.send(Err(NetError::Io(io::Error::new(
                io::ErrorKind::ConnectionRefused,
                text.clone(),
            ))));
        }
        if let Some(sender) = closing.borrow_mut().take() {
            let _ = sender.send(Err(NetError::Io(io::Error::new(
                io::ErrorKind::ConnectionReset,
                text,
            ))));
        }
    });
    socket.set_onopen(Some(opened.as_ref().unchecked_ref()));
    socket.set_onmessage(Some(received.as_ref().unchecked_ref()));
    socket.set_onclose(Some(closed.as_ref().unchecked_ref()));
    let shared = Rc::new(BrowserSocket {
        socket,
        _opened: opened,
        _received: received,
        _closed: closed,
    });

    match open_receiver.await {
        Ok(Ok(())) => {}
        Ok(Err(error)) => return Err(error),
        Err(_) => return Err(NetError::Cancelled),
    }
    Ok(Transport {
        reader: Box::new(BrowserReader {
            messages: message_receiver,
            _socket: shared.clone(),
        }),
        writer: Box::new(BrowserWriter { socket: shared }),
        peer: url.to_string(),
    })
}
