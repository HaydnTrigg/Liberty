use std::collections::{HashMap, VecDeque};
use std::sync::{Arc, Mutex};

use crate::discovery::{Discovery, Query};
#[cfg(not(target_arch = "wasm32"))]
use crate::runtime;
use crate::runtime::{Cancellation, tick_count64};
use crate::{Guid, HostAnswer};

const LAN_INTERVAL: i32 = 1500;
const HOST_INTERVAL: i32 = 1000;
const ANSWER_WAIT: i32 = 3000;
#[cfg(not(target_arch = "wasm32"))]
const RECEIVE_BUFFER_SIZE: usize = 4096;

#[cfg(not(target_arch = "wasm32"))]
#[derive(Clone)]
struct OpenSocket {
    udp: Arc<tokio::net::UdpSocket>,
    ipv6: bool,
    stop: Cancellation,
}

struct FinderState {
    active_nonces: HashMap<u32, bool>,
    #[cfg(not(target_arch = "wasm32"))]
    socket: Option<OpenSocket>,
    cancellation: Cancellation,
    next_nonce: u32,
    enumerating_lan: bool,
    disposed: bool,
}

struct FinderShared {
    application: Guid,
    found: Mutex<VecDeque<HostAnswer>>,
    sync: Mutex<FinderState>,
}

pub struct ServerFinder {
    shared: Arc<FinderShared>,
}

fn now() -> u32 {
    tick_count64() as u32
}

impl ServerFinder {
    pub fn new(application: Guid) -> ServerFinder {
        ServerFinder {
            shared: Arc::new(FinderShared {
                application,
                found: Mutex::new(VecDeque::new()),
                sync: Mutex::new(FinderState {
                    active_nonces: HashMap::new(),
                    #[cfg(not(target_arch = "wasm32"))]
                    socket: None,
                    cancellation: Cancellation::new(),
                    next_nonce: 1,
                    enumerating_lan: false,
                    disposed: false,
                }),
            }),
        }
    }

    pub fn application(&self) -> Guid {
        self.shared.application
    }

    pub fn is_enumerating_lan(&self) -> bool {
        self.shared.sync.lock().unwrap().enumerating_lan
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub fn enumerate_lan(&self) -> bool {
        let (udp, nonce, token) = {
            let mut state = self.shared.sync.lock().unwrap();
            if state.enumerating_lan {
                return true;
            }
            let Some(udp) = self.open_socket(&mut state) else {
                return false;
            };
            state.enumerating_lan = true;
            let nonce = state.next_nonce;
            state.next_nonce = state.next_nonce.wrapping_add(1);
            state.active_nonces.insert(nonce, true);
            (udp, nonce, state.cancellation.clone())
        };
        runtime::spawn(native::broadcast_loop(
            self.shared.application,
            udp,
            nonce,
            token,
        ));
        true
    }

    #[cfg(target_arch = "wasm32")]
    pub fn enumerate_lan(&self) -> bool {
        liberty_platform::Log::once(
            liberty_platform::LogSeverity::Warning,
            "ServerFinder.EnumerateLan",
            "Cannot enumerate servers: the browser has no local network enumeration",
        );
        false
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub fn enumerate_host(&self, host: &str, port: u16, count: u32) -> bool {
        let (udp, nonce, token) = {
            let mut state = self.shared.sync.lock().unwrap();
            let Some(udp) = self.open_socket(&mut state) else {
                return false;
            };
            let nonce = state.next_nonce;
            state.next_nonce = state.next_nonce.wrapping_add(1);
            state.active_nonces.insert(nonce, false);
            (udp, nonce, state.cancellation.clone())
        };
        runtime::spawn(native::query_loop(
            self.shared.clone(),
            udp,
            host.to_string(),
            port,
            count.max(1),
            nonce,
            token,
        ));
        true
    }

    #[cfg(target_arch = "wasm32")]
    pub fn enumerate_host(&self, _host: &str, _port: u16, _count: u32) -> bool {
        liberty_platform::Log::once(
            liberty_platform::LogSeverity::Warning,
            "ServerFinder.EnumerateHost",
            "Cannot enumerate a server: the browser cannot send UDP queries",
        );
        false
    }

    pub fn cancel(&self) {
        let mut state = self.shared.sync.lock().unwrap();
        state.cancellation.cancel();
        state.cancellation = Cancellation::new();
        state.active_nonces.clear();
        state.enumerating_lan = false;
    }

    pub fn poll(&self, found: &mut dyn FnMut(HostAnswer)) {
        loop {
            let Some(answer) = self.shared.found.lock().unwrap().pop_front() else {
                break;
            };
            found(answer);
        }
    }

    pub fn dispose(&self) {
        let mut state = self.shared.sync.lock().unwrap();
        state.disposed = true;
        state.cancellation.cancel();
        state.active_nonces.clear();
        state.enumerating_lan = false;
        #[cfg(not(target_arch = "wasm32"))]
        if let Some(socket) = state.socket.take() {
            socket.stop.cancel();
        }
    }

    #[cfg(not(target_arch = "wasm32"))]
    fn open_socket(&self, state: &mut FinderState) -> Option<OpenSocket> {
        use liberty_platform::Log;
        if state.socket.is_some() || state.disposed {
            return state.socket.clone();
        }
        let opened = Discovery::create_udp_socket().and_then(|udp| {
            udp.socket.set_broadcast(true)?;
            udp.socket
                .bind(&std::net::SocketAddr::new(crate::NetworkAddress::any(&udp), 0).into())?;
            let ipv6 = udp.ipv6;
            Ok((Discovery::open(udp)?, ipv6))
        });
        let (udp, ipv6) = match opened {
            Ok(opened) => opened,
            Err(error) => {
                Log::warning(&format!("Cannot enumerate servers: {error}"));
                return None;
            }
        };
        let socket = OpenSocket {
            udp,
            ipv6,
            stop: Cancellation::new(),
        };
        state.socket = Some(socket.clone());
        let shared = self.shared.clone();
        runtime::spawn(Discovery::receive(
            socket.udp.clone(),
            RECEIVE_BUFFER_SIZE,
            socket.stop.clone(),
            move |datagram, sender| {
                answered(&shared, datagram, crate::NetworkAddress::text(sender))
            },
        ));
        Some(socket)
    }
}

impl Drop for ServerFinder {
    fn drop(&mut self) {
        self.dispose();
    }
}

fn answered(shared: &FinderShared, datagram: &[u8], address: String) {
    let (query, server) = Discovery::read_answer(datagram, shared.application);
    let from_lan;
    {
        let state = shared.sync.lock().unwrap();
        if query == Query::none() {
            return;
        }
        let Some(&lan) = state.active_nonces.get(&query.nonce) else {
            return;
        };
        from_lan = lan;
    }
    shared.found.lock().unwrap().push_back(HostAnswer {
        address,
        round_trip: now().wrapping_sub(query.sent),
        is_lan: from_lan,
        server,
    });
}

#[cfg(not(target_arch = "wasm32"))]
mod native {
    use std::net::{IpAddr, Ipv4Addr, SocketAddr, SocketAddrV6};
    use std::sync::Arc;

    use super::{ANSWER_WAIT, FinderShared, HOST_INTERVAL, LAN_INTERVAL, OpenSocket, now};
    use crate::discovery::{Discovery, Query};
    use crate::runtime::{self, Cancellation};
    use crate::transport::NetError;
    use crate::{Guid, NetworkAddress, Protocol};

    pub(super) async fn broadcast_loop(
        application: Guid,
        udp: OpenSocket,
        nonce: u32,
        token: Cancellation,
    ) {
        while !token.is_cancelled() {
            let query = Discovery::write_query(application, Query { nonce, sent: now() });
            for address in broadcast_addresses() {
                Discovery::send(
                    &udp.udp,
                    &query,
                    NetworkAddress::end_point(
                        udp.ipv6,
                        IpAddr::V4(address),
                        0,
                        Protocol::DISCOVERY_PORT as u16,
                    ),
                )
                .await;
            }
            for (group, scope) in NetworkAddress::discovery_groups(udp.ipv6) {
                Discovery::send(
                    &udp.udp,
                    &query,
                    SocketAddr::V6(SocketAddrV6::new(
                        group,
                        Protocol::DISCOVERY_PORT as u16,
                        0,
                        scope,
                    )),
                )
                .await;
            }
            if token.run(runtime::sleep(LAN_INTERVAL)).await.is_none() {
                break;
            }
        }
    }

    pub(super) async fn query_loop(
        shared: Arc<FinderShared>,
        udp: OpenSocket,
        host: String,
        port: u16,
        count: u32,
        nonce: u32,
        token: Cancellation,
    ) {
        let application = shared.application;
        let _: Result<(), NetError> = async {
            let (address, scope) = token
                .run(Discovery::resolve(&host))
                .await
                .ok_or(NetError::Cancelled)??;
            for query_index in 0..count {
                if query_index != 0 {
                    token
                        .run(runtime::sleep(HOST_INTERVAL))
                        .await
                        .ok_or(NetError::Cancelled)?;
                }
                Discovery::send(
                    &udp.udp,
                    &Discovery::write_query(application, Query { nonce, sent: now() }),
                    NetworkAddress::end_point(udp.ipv6, address, scope, port),
                )
                .await;
            }
            token
                .run(runtime::sleep(ANSWER_WAIT))
                .await
                .ok_or(NetError::Cancelled)?;
            Ok(())
        }
        .await;
        shared.sync.lock().unwrap().active_nonces.remove(&nonce);
    }

    fn broadcast_addresses() -> Vec<Ipv4Addr> {
        let mut addresses = vec![Ipv4Addr::BROADCAST];
        for adapter in if_addrs::get_if_addrs().unwrap_or_default() {
            if !adapter.is_oper_up() {
                continue;
            }
            let if_addrs::IfAddr::V4(unicast) = &adapter.addr else {
                continue;
            };
            let subnet = Ipv4Addr::from(u32::from(unicast.ip) | !u32::from(unicast.netmask));
            if !addresses.contains(&subnet) {
                addresses.push(subnet);
            }
        }
        addresses
    }
}
