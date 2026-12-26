use std::collections::VecDeque;
use std::sync::Mutex;

use liberty_platform::Log;

use crate::connection::{ClosedCallback, ReceivedCallback};
use crate::event_kind::EventKind;
use crate::frame_codec::{FrameCodec, Hello};
use crate::frame_kind::FrameKind;
use crate::runtime::{self, Shared, tick_count64};
use crate::transport::NetError;
use crate::{
    ConnectResult, Connection, ConnectionStatistics, Guid, IClientHandler, NetworkAddress, Protocol,
};

struct Event {
    kind: EventKind,
    result: ConnectResult,
    data: Vec<u8>,
}

#[derive(Clone, Copy)]
struct PingState {
    send_time: i64,
    send_count: u32,
    receive_count: u32,
    last_delay: i64,
}

impl PingState {
    fn fresh() -> PingState {
        PingState {
            send_time: tick_count64(),
            send_count: 0,
            receive_count: 0,
            last_delay: 0,
        }
    }
}

struct ClientState {
    connection: Option<Connection>,
    attempt_number: i32,
    connecting: bool,
    disposed: bool,
    ping: PingState,
}

struct ClientShared {
    application_id: Guid,
    events: Mutex<VecDeque<Event>>,
    sync: Mutex<ClientState>,
}

pub struct ClientSession {
    shared: Shared<ClientShared>,
}

impl ClientSession {
    pub fn new(application: Guid) -> ClientSession {
        ClientSession {
            shared: Shared::new(ClientShared {
                application_id: application,
                events: Mutex::new(VecDeque::new()),
                sync: Mutex::new(ClientState {
                    connection: None,
                    attempt_number: 0,
                    connecting: false,
                    disposed: false,
                    ping: PingState {
                        send_time: 0,
                        send_count: 0,
                        receive_count: 0,
                        last_delay: 0,
                    },
                }),
            }),
        }
    }

    pub fn connect(&self, hosts: &[&str], ports: &[u16], password: &str, source_port: u16) -> bool {
        let this_attempt;
        {
            let mut state = self.shared.sync.lock().unwrap();
            if state.disposed
                || state.connecting
                || state.connection.is_some()
                || hosts.is_empty()
                || ports.is_empty()
            {
                return false;
            }
            state.connecting = true;
            state.attempt_number = state.attempt_number.wrapping_add(1);
            this_attempt = state.attempt_number;
            state.ping = PingState::fresh();
        }
        let hosts = hosts.iter().map(|host| host.to_string()).collect();
        runtime::spawn(connect_async(
            self.shared.clone(),
            this_attempt,
            hosts,
            ports.to_vec(),
            password.to_string(),
            source_port,
        ));
        true
    }

    pub fn close(&self) {
        let leaving = {
            let mut state = self.shared.sync.lock().unwrap();
            state.attempt_number = state.attempt_number.wrapping_add(1);
            state.connecting = false;
            state.connection.take()
        };
        if let Some(leaving) = leaving {
            leaving.disconnect();
        }
        self.shared.events.lock().unwrap().clear();
    }

    pub fn send(&self, message: &[u8]) -> bool {
        let server = self.shared.sync.lock().unwrap().connection.clone();
        server.is_some_and(|server| server.send(message))
    }

    pub fn poll(&self, handler: &mut dyn IClientHandler) {
        self.ping();
        loop {
            let Some(next) = self.shared.events.lock().unwrap().pop_front() else {
                break;
            };
            match next.kind {
                EventKind::Connected => handler.connected(next.result),
                EventKind::Received => handler.received(&next.data),
                EventKind::Disconnected => handler.disconnected(),
                EventKind::Pinged => {}
            }
        }
    }

    pub fn ping_delay(&self) -> u32 {
        let state = self.shared.sync.lock().unwrap();
        if state.ping.send_count == 0 {
            return 0;
        }
        if state.ping.send_count == state.ping.receive_count {
            return state.ping.last_delay as u32;
        }
        (tick_count64() - state.ping.send_time).max(state.ping.last_delay) as u32
    }

    pub fn pings_answered(&self) -> u32 {
        self.shared.sync.lock().unwrap().ping.receive_count
    }

    pub fn is_connected(&self) -> bool {
        self.shared.sync.lock().unwrap().connection.is_some()
    }

    pub fn statistics(&self) -> ConnectionStatistics {
        let server = self.shared.sync.lock().unwrap().connection.clone();
        server.map(|server| server.statistics()).unwrap_or_default()
    }

    pub fn dispose(&self) {
        self.close();
        self.shared.sync.lock().unwrap().disposed = true;
    }

    fn ping(&self) {
        let server;
        let sequence;
        {
            let mut state = self.shared.sync.lock().unwrap();
            let now = tick_count64();
            let Some(connection) = state.connection.clone() else {
                return;
            };
            if state.ping.send_count != state.ping.receive_count
                || now - state.ping.send_time < Protocol::PING_INTERVAL as i64
            {
                return;
            }
            sequence = state.ping.send_count.wrapping_add(1);
            state.ping.send_time = now;
            state.ping.send_count = sequence;
            server = connection;
        }
        server.send_frame(FrameCodec::frame_number(FrameKind::Ping, sequence));
    }
}

impl Drop for ClientSession {
    fn drop(&mut self) {
        self.dispose();
    }
}

async fn connect_async(
    shared: Shared<ClientShared>,
    this_attempt: i32,
    hosts: Vec<String>,
    ports: Vec<u16>,
    password: String,
    source_port: u16,
) {
    let mut result = ConnectResult::Failed;
    for (host, port) in attempts(&hosts, &ports) {
        let made;
        (result, made) = attempt_async(&shared, host, port, &password, source_port).await;
        let Some(made) = made else {
            if result != ConnectResult::Failed {
                break;
            }
            continue;
        };
        {
            let mut state = shared.sync.lock().unwrap();
            if this_attempt != state.attempt_number {
                drop(state);
                made.abort();
                return;
            }
            state.connecting = false;
            state.connection = Some(made.clone());
            shared.events.lock().unwrap().push_back(Event {
                kind: EventKind::Connected,
                result: ConnectResult::Ok,
                data: Vec::new(),
            });
        }
        let receiving = shared.clone();
        let on_received: ReceivedCallback =
            Shared::new(move |from: &Connection, kind: FrameKind, body: Vec<u8>| {
                received(&receiving, from, kind, body)
            });
        let closing = shared.clone();
        let on_closed: ClosedCallback = Box::new(move |gone: &Connection| closed(&closing, gone));
        made.start(on_received, on_closed);
        return;
    }
    let mut state = shared.sync.lock().unwrap();
    if this_attempt != state.attempt_number {
        return;
    }
    state.connecting = false;
    shared.events.lock().unwrap().push_back(Event {
        kind: EventKind::Connected,
        result,
        data: Vec::new(),
    });
}

fn attempts<'a>(hosts: &'a [String], ports: &'a [u16]) -> impl Iterator<Item = (&'a str, u16)> {
    hosts
        .iter()
        .flat_map(move |host| ports.iter().map(move |&port| (host.as_str(), port)))
}

async fn attempt_async(
    shared: &ClientShared,
    host: &str,
    port: u16,
    password: &str,
    source_port: u16,
) -> (ConnectResult, Option<Connection>) {
    let mut made: Option<Connection> = None;
    let exchanged = runtime::timeout(Protocol::CONNECT_TIMEOUT, async {
        let transport = connect_transport(host, port, source_port).await?;
        let connection = Connection::new(transport);
        made = Some(connection.clone());
        connection
            .write_async(FrameCodec::write_hello(&Hello {
                version: Protocol::VERSION,
                application: shared.application_id,
                password: password.to_string(),
            }))
            .await?;
        connection.read_frame_async().await
    })
    .await
    .unwrap_or(Err(NetError::Cancelled));

    match exchanged {
        Ok((FrameKind::Welcome, _)) => (ConnectResult::Ok, made),
        Ok((kind, body)) => {
            if let Some(connection) = &made {
                connection.abort();
            }
            let refused = match (
                kind,
                body.first().copied().and_then(ConnectResult::from_value),
            ) {
                (FrameKind::Reject, Some(reason)) if reason != ConnectResult::Ok => reason,
                _ => ConnectResult::Failed,
            };
            Log::notice(&format!(
                "{} refused the connection ({refused}).",
                NetworkAddress::join(host, port as i32)
            ));
            (refused, None)
        }
        Err(error) => {
            if let Some(connection) = &made {
                connection.abort();
            }
            let reason = match error {
                NetError::Cancelled => "timed out".to_string(),
                error => error.to_string(),
            };
            Log::notice(&format!(
                "Could not connect to {}: {reason}",
                NetworkAddress::join(host, port as i32)
            ));
            (ConnectResult::Failed, None)
        }
    }
}

#[cfg(not(target_arch = "wasm32"))]
async fn connect_transport(
    host: &str,
    port: u16,
    source_port: u16,
) -> Result<crate::transport::Transport, NetError> {
    use std::net::SocketAddr;
    let socket = NetworkAddress::create_socket(socket2::Type::STREAM, socket2::Protocol::TCP)?;
    let (address, scope) = crate::discovery::Discovery::resolve(host).await?;
    if source_port != 0 {
        socket.socket.set_reuse_address(true)?;
        socket
            .socket
            .bind(&SocketAddr::new(NetworkAddress::any(&socket), source_port).into())?;
    }
    let ipv6 = socket.ipv6;
    socket.socket.set_nonblocking(true)?;
    let stream: std::net::TcpStream = socket.socket.into();
    let stream = tokio::net::TcpSocket::from_std_stream(stream)
        .connect(NetworkAddress::end_point(ipv6, address, scope, port))
        .await?;
    Ok(crate::transport::tcp(stream))
}

#[cfg(target_arch = "wasm32")]
async fn connect_transport(
    host: &str,
    port: u16,
    _source_port: u16,
) -> Result<crate::transport::Transport, NetError> {
    crate::transport::connect_web_socket(&NetworkAddress::web_socket_url(host, port as i32)).await
}

fn received(shared: &ClientShared, _from: &Connection, kind: FrameKind, body: Vec<u8>) {
    match kind {
        FrameKind::Batch => {
            shared.events.lock().unwrap().push_back(Event {
                kind: EventKind::Received,
                result: ConnectResult::Ok,
                data: body,
            });
        }
        FrameKind::Pong => {
            let mut state = shared.sync.lock().unwrap();
            state.ping.last_delay = tick_count64() - state.ping.send_time;
            state.ping.receive_count = state.ping.receive_count.wrapping_add(1);
        }
        _ => {}
    }
}

fn closed(shared: &ClientShared, gone: &Connection) {
    let mut state = shared.sync.lock().unwrap();
    if state.connection.as_ref() != Some(gone) {
        return;
    }
    state.connection = None;
    state.ping = PingState::fresh();
    shared.events.lock().unwrap().push_back(Event {
        kind: EventKind::Disconnected,
        result: ConnectResult::Ok,
        data: Vec::new(),
    });
}
