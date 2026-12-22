use std::net::IpAddr;

const PAYLOAD: &[u8; 8] = b"Liberty!";

pub(crate) fn round_trip(address: IpAddr, scope: u32, timeout: u32) -> Option<u32> {
    platform::round_trip(address, scope, timeout)
}

#[cfg(windows)]
mod platform {
    use std::net::IpAddr;
    use std::ptr::{null, null_mut};

    use windows_sys::Win32::Foundation::INVALID_HANDLE_VALUE;
    use windows_sys::Win32::NetworkManagement::IpHelper::{
        ICMP_ECHO_REPLY, ICMPV6_ECHO_REPLY_LH, Icmp6CreateFile, Icmp6SendEcho2, IcmpCloseHandle,
        IcmpCreateFile, IcmpSendEcho2,
    };
    use windows_sys::Win32::Networking::WinSock::{AF_INET6, IN6_ADDR, IN6_ADDR_0, SOCKADDR_IN6};

    use super::PAYLOAD;

    pub(super) fn round_trip(address: IpAddr, scope: u32, timeout: u32) -> Option<u32> {
        let mut reply = [0u64; 32];
        let size = size_of_val(&reply) as u32;
        let data = PAYLOAD.as_ptr().cast();
        let length = PAYLOAD.len() as u16;
        unsafe {
            let handle = match address {
                IpAddr::V4(_) => IcmpCreateFile(),
                IpAddr::V6(_) => Icmp6CreateFile(),
            };
            if handle == INVALID_HANDLE_VALUE {
                return None;
            }
            let replies = match address {
                IpAddr::V4(address) => IcmpSendEcho2(
                    handle,
                    null_mut(),
                    None,
                    null(),
                    u32::from_ne_bytes(address.octets()),
                    data,
                    length,
                    null(),
                    reply.as_mut_ptr().cast(),
                    size,
                    timeout,
                ),
                IpAddr::V6(address) => {
                    let source = SOCKADDR_IN6 {
                        sin6_family: AF_INET6,
                        ..Default::default()
                    };
                    let mut destination = SOCKADDR_IN6 {
                        sin6_family: AF_INET6,
                        sin6_addr: IN6_ADDR {
                            u: IN6_ADDR_0 {
                                Byte: address.octets(),
                            },
                        },
                        ..Default::default()
                    };
                    destination.Anonymous.sin6_scope_id = scope;
                    Icmp6SendEcho2(
                        handle,
                        null_mut(),
                        None,
                        null(),
                        &source,
                        &destination,
                        data,
                        length,
                        null(),
                        reply.as_mut_ptr().cast(),
                        size,
                        timeout,
                    )
                }
            };
            IcmpCloseHandle(handle);
            if replies == 0 {
                return None;
            }
            let (status, time) = match address {
                IpAddr::V4(_) => {
                    let reply = reply.as_ptr().cast::<ICMP_ECHO_REPLY>().read();
                    (reply.Status, reply.RoundTripTime)
                }
                IpAddr::V6(_) => {
                    let reply = reply.as_ptr().cast::<ICMPV6_ECHO_REPLY_LH>().read();
                    (reply.Status, reply.RoundTripTime)
                }
            };
            (status == 0).then_some(time)
        }
    }
}

#[cfg(unix)]
mod platform {
    use std::io::Read;
    use std::net::{IpAddr, SocketAddr, SocketAddrV6};
    use std::time::{Duration, Instant};

    use socket2::{Domain, Protocol, Socket, Type};

    use super::PAYLOAD;

    fn checksum(packet: &[u8]) -> u16 {
        let sum: u32 = packet
            .chunks(2)
            .map(|pair| u32::from(u16::from_be_bytes([pair[0], *pair.get(1).unwrap_or(&0)])))
            .sum();
        let sum = (sum & 0xffff) + (sum >> 16);
        !((sum & 0xffff) + (sum >> 16)) as u16
    }

    pub(super) fn round_trip(address: IpAddr, scope: u32, timeout: u32) -> Option<u32> {
        let (domain, protocol, request, reply, target) = match address {
            IpAddr::V4(_) => (
                Domain::IPV4,
                Protocol::ICMPV4,
                8,
                0,
                SocketAddr::new(address, 0),
            ),
            IpAddr::V6(address) => (
                Domain::IPV6,
                Protocol::ICMPV6,
                128,
                129,
                SocketAddrV6::new(address, 0, 0, scope).into(),
            ),
        };
        let mut socket = Socket::new(domain, Type::DGRAM, Some(protocol)).ok()?;
        socket.connect(&target.into()).ok()?;
        let mut packet = [0; 16];
        packet[0] = request;
        packet[7] = 1;
        packet[8..].copy_from_slice(PAYLOAD);
        if address.is_ipv4() {
            let sum = checksum(&packet);
            packet[2..4].copy_from_slice(&sum.to_be_bytes());
        }
        let started = Instant::now();
        let timeout = Duration::from_millis(timeout as u64);
        socket.send(&packet).ok()?;
        let mut buffer = [0; 256];
        loop {
            let left = timeout.checked_sub(started.elapsed())?;
            socket.set_read_timeout(Some(left)).ok()?;
            let read = socket.read(&mut buffer).ok()?;
            let mut answer = &buffer[..read];
            if address.is_ipv4() && answer.first().is_some_and(|first| first >> 4 == 4) {
                answer = answer.get(usize::from(answer[0] & 15) * 4..)?;
            }
            if answer.len() == packet.len() && answer[0] == reply && answer[6..] == packet[6..] {
                return Some(started.elapsed().as_millis() as u32);
            }
        }
    }
}
