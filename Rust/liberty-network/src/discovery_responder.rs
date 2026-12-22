use std::net::SocketAddr;
use std::sync::Arc;

use liberty_platform::Log;
use tokio::net::UdpSocket;

use crate::discovery::{Discovery, Query};
use crate::host_session::HostShared;
use crate::network_address::NetworkAddress;
use crate::runtime::{self, Cancellation};
use crate::{Guid, Protocol};

const RECEIVE_BUFFER_SIZE: usize = 1024;

pub(crate) struct DiscoveryResponder {
    stop: Cancellation,
}

impl DiscoveryResponder {
    fn new(
        session: Arc<HostShared>,
        application: Guid,
        game_port: Arc<UdpSocket>,
        shared_port: Option<Arc<UdpSocket>>,
    ) -> DiscoveryResponder {
        let stop = Cancellation::new();
        let queried = {
            let reply = game_port.clone();
            move |datagram: &[u8], sender: SocketAddr| {
                Self::queried(&session, application, &reply, datagram, sender)
            }
        };
        runtime::spawn(Discovery::receive(
            game_port,
            RECEIVE_BUFFER_SIZE,
            stop.clone(),
            queried.clone(),
        ));
        if let Some(shared_port) = shared_port {
            runtime::spawn(Discovery::receive(
                shared_port,
                RECEIVE_BUFFER_SIZE,
                stop.clone(),
                queried,
            ));
        }
        DiscoveryResponder { stop }
    }

    pub fn start(
        session: Arc<HostShared>,
        application: Guid,
        port: u16,
    ) -> Option<DiscoveryResponder> {
        let game_port = match Self::bind_game_port(port) {
            Ok(socket) => socket,
            Err(error) => {
                Log::warning(&format!(
                    "Cannot answer enumerations on UDP port {port}: {error}"
                ));
                return None;
            }
        };

        let shared_port = match Self::bind_shared_port() {
            Ok(socket) => Some(socket),
            Err(error) => {
                Log::warning(&format!(
                    "Cannot answer the local network's enumerations on UDP port {}: {error}",
                    Protocol::DISCOVERY_PORT
                ));
                None
            }
        };
        Some(Self::new(session, application, game_port, shared_port))
    }

    fn bind_game_port(port: u16) -> std::io::Result<Arc<UdpSocket>> {
        let socket = Discovery::create_udp_socket()?;
        NetworkAddress::exclusive_address_use(&socket.socket);
        socket
            .socket
            .bind(&SocketAddr::new(NetworkAddress::any(&socket), port).into())?;
        Discovery::open(socket)
    }

    fn bind_shared_port() -> std::io::Result<Arc<UdpSocket>> {
        let socket = Discovery::create_udp_socket()?;
        socket.socket.set_reuse_address(true)?;
        #[cfg(unix)]
        socket.socket.set_reuse_port(true)?;
        socket.socket.bind(
            &SocketAddr::new(
                NetworkAddress::any(&socket),
                Protocol::DISCOVERY_PORT as u16,
            )
            .into(),
        )?;
        for (group, interface) in NetworkAddress::discovery_groups(socket.ipv6) {
            if let Err(error) = socket.socket.join_multicast_v6(&group, interface) {
                Log::warning(&format!(
                    "Cannot answer IPv6 enumerations on interface {interface}: {error}"
                ));
            }
        }
        Discovery::open(socket)
    }

    pub fn dispose(&self) {
        self.stop.cancel();
    }

    fn queried(
        session: &Arc<HostShared>,
        application: Guid,
        reply: &Arc<UdpSocket>,
        datagram: &[u8],
        sender: SocketAddr,
    ) {
        let query = Discovery::read_query(datagram, application);
        if query != Query::none() {
            let answer = Discovery::write_answer(application, query, &session.info());
            let reply = reply.clone();
            runtime::spawn(async move { Discovery::send(&reply, &answer, sender).await });
        }
    }
}
