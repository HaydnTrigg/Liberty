use std::io::Cursor;

use futures_util::stream::{SplitSink, SplitStream};
use futures_util::{SinkExt, StreamExt};
use tokio::io::{AsyncRead, AsyncReadExt, AsyncWrite, AsyncWriteExt};
use tokio_tungstenite::WebSocketStream;
use tokio_tungstenite::tungstenite::Message;
use tokio_tungstenite::tungstenite::protocol::WebSocketConfig;

use super::{FrameReader, FrameWriter, NetError, Transport};
use crate::Protocol;
use crate::frame_codec::FrameCodec;
use crate::frame_kind::FrameKind;
use crate::runtime::BoxFuture;

const MAX_REQUEST_HEAD: usize = 8 << 10;

struct WebSocketReader<S>(SplitStream<WebSocketStream<S>>);

struct WebSocketWriter<S>(SplitSink<WebSocketStream<S>, Message>);

fn closed() -> NetError {
    NetError::Io(std::io::Error::new(
        std::io::ErrorKind::UnexpectedEof,
        "the WebSocket closed",
    ))
}

fn failed(error: tokio_tungstenite::tungstenite::Error) -> NetError {
    NetError::Io(std::io::Error::other(error.to_string()))
}

impl<S: AsyncRead + AsyncWrite + Unpin + Send> FrameReader for WebSocketReader<S> {
    fn read_frame(&mut self) -> BoxFuture<'_, Result<(FrameKind, Vec<u8>), NetError>> {
        Box::pin(async move {
            loop {
                match self.0.next().await {
                    None | Some(Ok(Message::Close(_))) => return Err(closed()),
                    Some(Err(error)) => return Err(failed(error)),
                    Some(Ok(Message::Binary(message))) => {
                        return FrameCodec::read_message(&message);
                    }
                    Some(Ok(Message::Text(_))) => {
                        return Err(NetError::InvalidData(
                            "a WebSocket text message".to_string(),
                        ));
                    }
                    Some(Ok(_)) => {}
                }
            }
        })
    }
}

impl<S: AsyncRead + AsyncWrite + Unpin + Send> FrameWriter for WebSocketWriter<S> {
    fn write(&mut self, frame: Vec<u8>) -> BoxFuture<'_, Result<(), NetError>> {
        Box::pin(async move {
            self.0
                .send(Message::Binary(frame.into()))
                .await
                .map_err(failed)
        })
    }

    fn shutdown_send(&mut self) -> BoxFuture<'_, ()> {
        Box::pin(async move {
            let _ = self.0.close().await;
        })
    }
}

async fn read_head<S: AsyncRead + Unpin>(stream: &mut S) -> Result<Vec<u8>, NetError> {
    let mut head = Vec::new();
    let mut buffer = [0u8; 1024];
    while !head.windows(4).any(|end| end == b"\r\n\r\n") {
        if head.len() > MAX_REQUEST_HEAD {
            return Err(NetError::InvalidData(
                "an HTTP request head that is too long".to_string(),
            ));
        }
        let read = stream.read(&mut buffer).await?;
        if read == 0 {
            return Err(closed());
        }
        head.extend_from_slice(&buffer[..read]);
    }
    Ok(head)
}

fn is_info_request(head: &[u8]) -> bool {
    let mut words = head.split(|&byte| byte == b' ' || byte == b'\r');
    words.next() == Some(b"GET")
        && words.next().is_some_and(|target| {
            target.split(|&byte| byte == b'?').next() == Some(Protocol::SERVER_INFO_PATH.as_bytes())
        })
}

async fn answer_info<S: AsyncWrite + Unpin>(mut stream: S, body: String) -> Result<(), NetError> {
    let response = format!(
        "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {}\r\nAccess-Control-Allow-Origin: *\r\nTiming-Allow-Origin: *\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n{body}",
        body.len()
    );
    stream.write_all(response.as_bytes()).await?;
    stream.shutdown().await?;
    Ok(())
}

pub(crate) async fn accept_web_socket<S: AsyncRead + AsyncWrite + Unpin + Send + 'static>(
    mut stream: S,
    peer: String,
    info: impl FnOnce() -> String,
) -> Result<Option<Transport>, NetError> {
    let head = read_head(&mut stream).await?;
    if is_info_request(&head) {
        answer_info(stream, info()).await?;
        return Ok(None);
    }
    let (reader, writer) = tokio::io::split(stream);
    let stream = tokio::io::join(Cursor::new(head).chain(reader), writer);
    let limit = Protocol::MAX_FRAME_SIZE as usize + size_of::<u32>();
    let config = WebSocketConfig::default()
        .max_message_size(Some(limit))
        .max_frame_size(Some(limit));
    let socket = tokio_tungstenite::accept_async_with_config(stream, Some(config))
        .await
        .map_err(failed)?;
    let (sink, stream) = socket.split();
    Ok(Some(Transport {
        reader: Box::new(WebSocketReader(stream)),
        writer: Box::new(WebSocketWriter(sink)),
        peer,
    }))
}
