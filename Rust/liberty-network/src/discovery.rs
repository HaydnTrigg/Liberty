use crate::wire::{Wire, WireError, WireReader, WireWriter};
use crate::{Guid, ListedServer, Protocol};

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub(crate) struct Query {
    pub nonce: u32,
    pub sent: u32,
}

impl Query {
    pub fn none() -> Query {
        Query { nonce: 0, sent: 0 }
    }
}

const QUERY_MAGIC: &[u8] = b"LBNQ";
const ANSWER_MAGIC: &[u8] = b"LBNR";

pub(crate) struct Discovery;

impl Discovery {
    pub fn write_query(application: Guid, query: Query) -> Vec<u8> {
        Wire::write(|writer| Self::write_header(writer, QUERY_MAGIC, application, query))
    }

    pub fn read_query(datagram: &[u8], application: Guid) -> Query {
        Wire::read(datagram, Query::none(), |reader| {
            Self::read_header(reader, QUERY_MAGIC, application)
        })
    }

    pub fn write_answer(application: Guid, query: Query, server: &ListedServer) -> Vec<u8> {
        Wire::write(|writer| {
            Self::write_header(writer, ANSWER_MAGIC, application, query);
            writer.write_bytes(&serde_json::to_vec(server).expect("a listing serializes"));
        })
    }

    pub fn read_answer(datagram: &[u8], application: Guid) -> (Query, ListedServer) {
        Wire::read(
            datagram,
            (Query::none(), ListedServer::default()),
            |reader| {
                let query = Self::read_header(reader, ANSWER_MAGIC, application)?;
                let server = serde_json::from_slice(&reader.read_rest())
                    .map_err(|_| WireError::InvalidData)?;
                Ok((query, server))
            },
        )
    }

    fn write_header(writer: &mut WireWriter, magic: &[u8], application: Guid, query: Query) {
        writer.write_bytes(magic);
        writer.write_u16(Protocol::VERSION);
        writer.write_guid(application);
        writer.write_u32(query.nonce);
        writer.write_u32(query.sent);
    }

    fn read_header(
        reader: &mut WireReader,
        magic: &[u8],
        application: Guid,
    ) -> Result<Query, WireError> {
        if reader.read_bytes(magic.len() as i32) != magic
            || reader.read_u16()? != Protocol::VERSION
            || reader.read_guid()? != application
        {
            return Err(WireError::InvalidData);
        }
        Ok(Query {
            nonce: reader.read_u32()?,
            sent: reader.read_u32()?,
        })
    }
}

#[cfg(not(target_arch = "wasm32"))]
mod native {
    use std::io;
    use std::net::{IpAddr, SocketAddr};
    use std::sync::{Arc, LazyLock};

    use tokio::net::UdpSocket;

    use super::Discovery;
    use crate::NetworkAddress;
    use crate::network_address::DualSocket;
    use crate::runtime::{self, Cancellation};
    use crate::transport::NetError;

    static SUPPORTS_IPV6: LazyLock<bool> = LazyLock::new(|| {
        socket2::Socket::new(
            socket2::Domain::IPV6,
            socket2::Type::STREAM,
            Some(socket2::Protocol::TCP),
        )
        .is_ok()
    });

    impl Discovery {
        pub async fn resolve(host: &str) -> Result<(IpAddr, u32), NetError> {
            if let Some((address, scope)) = NetworkAddress::parse(host) {
                return Ok((NetworkAddress::normalize(address), scope));
            }
            let addresses = tokio::net::lookup_host((host, 0)).await?;
            for found in addresses {
                let address = NetworkAddress::normalize(found.ip());
                if address.is_ipv4() || *SUPPORTS_IPV6 {
                    let scope = if let SocketAddr::V6(ipv6) = found {
                        ipv6.scope_id()
                    } else {
                        0
                    };
                    return Ok((address, scope));
                }
            }
            Err(NetError::Io(io::Error::new(
                io::ErrorKind::NotFound,
                "No such host is known.",
            )))
        }

        pub fn create_udp_socket() -> io::Result<DualSocket> {
            let socket =
                NetworkAddress::create_socket(socket2::Type::DGRAM, socket2::Protocol::UDP)?;
            #[cfg(windows)]
            {
                use std::os::windows::io::AsRawSocket;
                use windows_sys::Win32::Networking::WinSock::{SIO_UDP_CONNRESET, WSAIoctl};
                let disabled: u32 = 0;
                let mut returned: u32 = 0;
                unsafe {
                    WSAIoctl(
                        socket.socket.as_raw_socket() as usize,
                        SIO_UDP_CONNRESET,
                        &disabled as *const u32 as *const core::ffi::c_void,
                        size_of::<u32>() as u32,
                        std::ptr::null_mut(),
                        0,
                        &mut returned,
                        std::ptr::null_mut(),
                        None,
                    );
                }
            }
            Ok(socket)
        }

        pub fn open(socket: DualSocket) -> io::Result<Arc<UdpSocket>> {
            socket.socket.set_nonblocking(true)?;
            let _entered = runtime::enter();
            Ok(Arc::new(UdpSocket::from_std(socket.socket.into())?))
        }

        pub async fn receive(
            socket: Arc<UdpSocket>,
            buffer_size: usize,
            stop: Cancellation,
            mut received: impl FnMut(&[u8], SocketAddr),
        ) {
            let mut buffer = vec![0u8; buffer_size];
            loop {
                match stop.run(socket.recv_from(&mut buffer)).await {
                    None => return,
                    Some(Err(_)) => continue,
                    Some(Ok((length, sender))) => received(&buffer[..length], sender),
                }
            }
        }

        pub async fn send(socket: &UdpSocket, datagram: &[u8], recipient: SocketAddr) {
            let _ = socket.send_to(datagram, recipient).await;
        }
    }
}
