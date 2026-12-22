use std::cell::{Cell, RefCell};
use std::collections::{HashMap, VecDeque};
use std::sync::Mutex;

use liberty_platform::Log;

use crate::event_kind::EventKind;
use crate::frame_codec::FrameCodec;
use crate::frame_kind::FrameKind;
use crate::network_trace::NetworkTrace;
#[cfg(not(target_arch = "wasm32"))]
use crate::runtime;
use crate::runtime::{Cancellation, Shared, tick_count64};
use crate::{Connection, Guid, IConnectionHandler, ListedServer, Protocol};

struct Event {
    kind: EventKind,
    connection: Connection,
    data: Vec<u8>,
}

pub(crate) struct HostState {
    connections: Vec<Connection>,
    hosting: bool,
    disposed: bool,
    next_connection_id: u32,
    port: u16,
    password: String,
    max_players: u32,
    info: ListedServer,
    web_socket_port: u16,
    secure: bool,
}

pub(crate) struct HostShared {
    events: Mutex<VecDeque<Event>>,
    sync: Mutex<HostState>,
}

impl HostShared {
    pub fn port(&self) -> u16 {
        self.sync.lock().unwrap().port
    }

    pub fn info(&self) -> ListedServer {
        let state = self.sync.lock().unwrap();
        ListedServer {
            players: state.connections.len() as i32,
            ..state.info.clone()
        }
    }
}

type Accept = Box<dyn FnMut(&Connection) -> Box<dyn IConnectionHandler>>;

pub struct HostSession {
    application_id: Guid,
    accept: RefCell<Accept>,
    shared: Shared<HostShared>,
    handlers: RefCell<HashMap<u32, Box<dyn IConnectionHandler>>>,
    web_socket_port: Cell<u16>,
    listening: RefCell<Option<Cancellation>>,
    #[cfg(not(target_arch = "wasm32"))]
    certificate: RefCell<Option<std::sync::Arc<rustls::ServerConfig>>>,
    #[cfg(not(target_arch = "wasm32"))]
    responder: RefCell<Option<crate::discovery_responder::DiscoveryResponder>>,
}

fn truncate(text: &str) -> String {
    let mut length = 0;
    let mut end = 0;
    for character in text.chars() {
        length += character.len_utf16();
        if length > Protocol::MAX_TEXT_LENGTH as usize {
            break;
        }
        end += character.len_utf8();
    }
    text[..end].to_string()
}

impl HostSession {
    pub fn new(application: Guid, accept: Accept) -> HostSession {
        HostSession {
            application_id: application,
            accept: RefCell::new(accept),
            shared: Shared::new(HostShared {
                events: Mutex::new(VecDeque::new()),
                sync: Mutex::new(HostState {
                    connections: Vec::new(),
                    hosting: false,
                    disposed: false,
                    next_connection_id: 1,
                    port: 0,
                    password: String::new(),
                    max_players: Protocol::DEFAULT_MAX_PLAYERS as u32,
                    info: ListedServer::default(),
                    web_socket_port: 0,
                    secure: false,
                }),
            }),
            handlers: RefCell::new(HashMap::new()),
            web_socket_port: Cell::new(Protocol::DEFAULT_WEB_SOCKET_PORT as u16),
            listening: RefCell::new(None),
            #[cfg(not(target_arch = "wasm32"))]
            certificate: RefCell::new(None),
            #[cfg(not(target_arch = "wasm32"))]
            responder: RefCell::new(None),
        }
    }

    pub fn port(&self) -> u16 {
        self.shared.port()
    }

    pub fn password(&self) -> String {
        self.shared.sync.lock().unwrap().password.clone()
    }

    pub fn set_password(&self, value: &str) {
        self.shared.sync.lock().unwrap().password = truncate(value);
    }

    pub fn max_players(&self) -> u32 {
        self.shared.sync.lock().unwrap().max_players
    }

    pub fn set_max_players(&self, value: u32) {
        self.shared.sync.lock().unwrap().max_players = value;
    }

    pub fn info(&self) -> ListedServer {
        self.shared.info()
    }

    pub fn set_info(&self, info: ListedServer) {
        self.shared.sync.lock().unwrap().info = info;
    }

    pub fn players(&self) -> i32 {
        self.shared.sync.lock().unwrap().connections.len() as i32
    }

    pub fn web_socket_port(&self) -> u16 {
        self.shared.sync.lock().unwrap().web_socket_port
    }

    pub fn set_web_socket_port(&self, port: u16) {
        self.web_socket_port.set(port);
    }

    pub fn is_secure(&self) -> bool {
        self.shared.sync.lock().unwrap().secure
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub fn set_certificate(&self, certificate_chain: &[u8], private_key: &[u8]) -> bool {
        match crate::tls::server_config(certificate_chain, private_key, &[b"http/1.1"]) {
            Ok(config) => {
                self.set_server_config(config);
                true
            }
            Err(error) => {
                Log::error(&format!("Cannot read the WebSocket certificate: {error}"));
                false
            }
        }
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub fn set_server_config(&self, config: std::sync::Arc<rustls::ServerConfig>) {
        *self.certificate.borrow_mut() = Some(config);
    }

    #[cfg(target_arch = "wasm32")]
    pub fn set_certificate(&self, _certificate_chain: &[u8], _private_key: &[u8]) -> bool {
        Log::error(
            "Cannot read the WebSocket certificate: there are no certificates in the browser",
        );
        false
    }

    #[cfg(target_arch = "wasm32")]
    pub fn host(&self, port: u16) -> bool {
        let port = if port == 0 {
            Protocol::DEFAULT_PORT as u16
        } else {
            port
        };
        Log::error(&format!(
            "Cannot host on TCP port {port}: the browser cannot listen for connections"
        ));
        false
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub fn host(&self, port: u16) -> bool {
        let port = if port == 0 {
            Protocol::DEFAULT_PORT as u16
        } else {
            port
        };
        let stop = Cancellation::new();
        {
            let mut state = self.shared.sync.lock().unwrap();
            if state.hosting || state.disposed {
                return state.hosting;
            }
            let listener = match native::listen(port) {
                Ok(listener) => listener,
                Err(error) => {
                    Log::error(&format!("Cannot host on TCP port {port}: {error}"));
                    return false;
                }
            };
            state.hosting = true;
            state.port = port;
            runtime::spawn(native::accept_loop(
                listener,
                self.shared.clone(),
                self.application_id,
                stop.clone(),
                None,
            ));
        }
        *self.listening.borrow_mut() = Some(stop.clone());
        *self.responder.borrow_mut() = crate::discovery_responder::DiscoveryResponder::start(
            self.shared.clone(),
            self.application_id,
            port,
        );
        Log::notice(&format!(
            "Hosting on TCP port {port}; enumerations on UDP ports {port} and {}.",
            Protocol::DISCOVERY_PORT
        ));

        let web_socket_port = self.web_socket_port.get();
        if web_socket_port != 0 {
            match native::listen(web_socket_port) {
                Ok(listener) => {
                    let certificate = self.certificate.borrow().clone();
                    {
                        let mut state = self.shared.sync.lock().unwrap();
                        state.web_socket_port = web_socket_port;
                        state.secure = certificate.is_some();
                    }
                    if certificate.is_some() {
                        Log::notice(&format!(
                            "Hosting WebSocket clients on TCP port {web_socket_port} (wss://)."
                        ));
                    } else {
                        Log::notice(&format!(
                            "Hosting WebSocket clients on TCP port {web_socket_port} (ws://)."
                        ));
                    }
                    let acceptor = certificate.map(tokio_rustls::TlsAcceptor::from);
                    runtime::spawn(native::accept_loop(
                        listener,
                        self.shared.clone(),
                        self.application_id,
                        stop,
                        Some(acceptor),
                    ));
                }
                Err(error) => Log::warning(&format!(
                    "Cannot host WebSocket clients on TCP port {web_socket_port}: {error}"
                )),
            }
        }
        true
    }

    pub fn poll(&self) {
        self.sample_queues();
        loop {
            let Some(next) = self.shared.events.lock().unwrap().pop_front() else {
                break;
            };
            let connection = next.connection;
            match next.kind {
                EventKind::Connected => {
                    let handler = (self.accept.borrow_mut())(&connection);
                    self.handlers.borrow_mut().insert(connection.id(), handler);
                }
                EventKind::Received => {
                    let handler = self.handlers.borrow_mut().remove(&connection.id());
                    if let Some(mut handler) = handler {
                        handler.received(&next.data);
                        self.handlers
                            .borrow_mut()
                            .entry(connection.id())
                            .or_insert(handler);
                    }
                }
                EventKind::Disconnected => {
                    let handler = self.handlers.borrow_mut().remove(&connection.id());
                    if let Some(mut handler) = handler {
                        handler.disconnected();
                    }
                }
                EventKind::Pinged => {
                    connection.send_frame(FrameCodec::frame_number(
                        FrameKind::Pong,
                        FrameCodec::read_number(&next.data),
                    ));
                }
            }
        }
    }

    pub fn dispose(&self) {
        let open = {
            let mut state = self.shared.sync.lock().unwrap();
            state.disposed = true;
            state.hosting = false;
            std::mem::take(&mut state.connections)
        };
        if let Some(listening) = self.listening.borrow_mut().take() {
            listening.cancel();
        }
        #[cfg(not(target_arch = "wasm32"))]
        if let Some(responder) = self.responder.borrow_mut().take() {
            responder.dispose();
        }
        for client in open {
            client.abort();
        }
        self.shared.events.lock().unwrap().clear();
        self.handlers.borrow_mut().clear();
    }

    fn sample_queues(&self) {
        let now = tick_count64();
        let state = self.shared.sync.lock().unwrap();
        for client in &state.connections {
            if client.update_queue_history(now) && NetworkTrace::enabled() {
                let statistics = client.statistics();
                NetworkTrace::queue(
                    client.id(),
                    statistics.throughput,
                    statistics.queued_bytes,
                    client.link_saturation(),
                );
            }
        }
    }
}

impl Drop for HostSession {
    fn drop(&mut self) {
        self.dispose();
    }
}

#[cfg(not(target_arch = "wasm32"))]
mod native {
    use std::io;
    use std::net::SocketAddr;
    use std::sync::Arc;

    use tokio::net::TcpListener;
    use tokio_rustls::TlsAcceptor;

    use liberty_platform::Log;

    use super::{Event, HostShared};
    use crate::connection::{ClosedCallback, ReceivedCallback};
    use crate::event_kind::EventKind;
    use crate::frame_codec::{FrameCodec, Hello};
    use crate::frame_kind::FrameKind;
    use crate::network_address::NetworkAddress;
    use crate::runtime::{self, BoxFuture, Cancellation};
    use crate::transport::{self, NetError, Transport};
    use crate::{ConnectResult, Connection, Guid, Protocol};

    pub(super) fn listen(port: u16) -> io::Result<TcpListener> {
        let socket = NetworkAddress::create_socket(socket2::Type::STREAM, socket2::Protocol::TCP)?;
        NetworkAddress::exclusive_address_use(&socket.socket);
        #[cfg(unix)]
        socket.socket.set_reuse_address(true)?;
        socket
            .socket
            .bind(&SocketAddr::new(NetworkAddress::any(&socket), port).into())?;
        socket.socket.listen(i32::MAX)?;
        socket.socket.set_nonblocking(true)?;
        let _entered = runtime::enter();
        TcpListener::from_std(socket.socket.into())
    }

    pub(super) async fn accept_loop(
        listener: TcpListener,
        shared: Arc<HostShared>,
        application: Guid,
        stop: Cancellation,
        web_socket: Option<Option<TlsAcceptor>>,
    ) {
        loop {
            let (stream, peer) = match stop.run(listener.accept()).await {
                Some(Ok(accepted)) => accepted,
                _ => return,
            };
            let info = {
                let shared = shared.clone();
                move || serde_json::to_string(&shared.info()).expect("a listing serializes")
            };
            let incoming: Incoming = match web_socket.clone() {
                None => Box::pin(async move { Ok(Some(transport::tcp(stream))) }),
                Some(None) => Box::pin(async move {
                    let _ = configure(&stream);
                    transport::accept_web_socket(stream, peer.to_string(), info).await
                }),
                Some(Some(acceptor)) => Box::pin(async move {
                    let _ = configure(&stream);
                    let secured = acceptor.accept(stream).await?;
                    transport::accept_web_socket(secured, peer.to_string(), info).await
                }),
            };
            runtime::spawn(handshake(shared.clone(), application, incoming));
        }
    }

    type Incoming = BoxFuture<'static, Result<Option<Transport>, NetError>>;

    fn configure(stream: &tokio::net::TcpStream) -> io::Result<()> {
        stream.set_nodelay(true)?;
        socket2::SockRef::from(stream).set_send_buffer_size(Protocol::SEND_BUFFER_SIZE as usize)
    }

    async fn handshake(shared: Arc<HostShared>, application: Guid, incoming: Incoming) {
        let mut made: Option<Connection> = None;
        let greeted = runtime::timeout(
            Protocol::HANDSHAKE_TIMEOUT,
            greet(&shared, application, incoming, &mut made),
        )
        .await;
        if matches!(greeted, Some(Ok(()))) {
            return;
        }
        if let Some(candidate) = made {
            shared
                .sync
                .lock()
                .unwrap()
                .connections
                .retain(|connection| *connection != candidate);
            candidate.abort();
        }
    }

    async fn greet(
        shared: &Arc<HostShared>,
        application: Guid,
        incoming: Incoming,
        made: &mut Option<Connection>,
    ) -> Result<(), NetError> {
        let Some(transport) = incoming.await? else {
            return Ok(());
        };
        let candidate = Connection::new(transport);
        *made = Some(candidate.clone());
        let (kind, body) = candidate.read_frame_async().await?;
        let hello = if kind == FrameKind::Hello {
            FrameCodec::read_hello(&body)
        } else {
            Hello::none()
        };
        if hello == Hello::none() {
            candidate.abort();
            return Ok(());
        }

        let mut refusal = ConnectResult::Ok;
        {
            let mut state = shared.sync.lock().unwrap();
            if hello.version != Protocol::VERSION || hello.application != application {
                refusal = ConnectResult::WrongProtocol;
            } else if hello.password != state.password {
                refusal = ConnectResult::InvalidPassword;
            } else if state.disposed || state.connections.len() as u32 >= state.max_players {
                refusal = ConnectResult::SessionFull;
            } else {
                candidate.set_id(state.next_connection_id);
                state.next_connection_id = state.next_connection_id.wrapping_add(1);
                state.connections.push(candidate.clone());
            }
        }
        if refusal != ConnectResult::Ok {
            candidate
                .write_async(FrameCodec::frame_byte(FrameKind::Reject, refusal as u8))
                .await?;
            candidate.shutdown_send().await;
            candidate.abort();
            Log::notice(&format!(
                "Refused a connection from {}: {refusal}.",
                candidate.peer()
            ));
            return Ok(());
        }

        candidate
            .write_async(FrameCodec::frame_empty(FrameKind::Welcome))
            .await?;
        shared.events.lock().unwrap().push_back(Event {
            kind: EventKind::Connected,
            connection: candidate.clone(),
            data: Vec::new(),
        });
        let receiving = shared.clone();
        let on_received: ReceivedCallback =
            Arc::new(move |from: &Connection, kind: FrameKind, body: Vec<u8>| {
                received(&receiving, from, kind, body)
            });
        let closing = shared.clone();
        let on_closed: ClosedCallback = Box::new(move |gone: &Connection| closed(&closing, gone));
        candidate.start(on_received, on_closed);
        Ok(())
    }

    fn received(shared: &HostShared, from: &Connection, kind: FrameKind, body: Vec<u8>) {
        let kind = match kind {
            FrameKind::Batch => EventKind::Received,
            FrameKind::Ping => EventKind::Pinged,
            _ => return,
        };
        shared.events.lock().unwrap().push_back(Event {
            kind,
            connection: from.clone(),
            data: body,
        });
    }

    fn closed(shared: &HostShared, gone: &Connection) {
        {
            let mut state = shared.sync.lock().unwrap();
            let Some(index) = state
                .connections
                .iter()
                .position(|connection| connection == gone)
            else {
                return;
            };
            state.connections.remove(index);
        }
        shared.events.lock().unwrap().push_back(Event {
            kind: EventKind::Disconnected,
            connection: gone.clone(),
            data: Vec::new(),
        });
    }
}
