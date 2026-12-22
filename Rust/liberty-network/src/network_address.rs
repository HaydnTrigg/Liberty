use std::net::{IpAddr, Ipv6Addr};

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub enum AddressFamily {
    #[default]
    Unspecified,
    InterNetwork,
    InterNetworkV6,
}

#[cfg(not(target_arch = "wasm32"))]
pub(crate) struct DualSocket {
    pub socket: socket2::Socket,
    pub ipv6: bool,
}

pub struct NetworkAddress;

impl NetworkAddress {
    pub fn normalize(address: IpAddr) -> IpAddr {
        address.to_canonical()
    }

    pub fn split_scheme(text: &str) -> (&str, &str) {
        match text.find("://") {
            Some(end) => (&text[..end + 3], text[end + 3..].trim_end_matches('/')),
            None => ("", text),
        }
    }

    pub fn join(host: &str, port: i32) -> String {
        let (scheme, host) = Self::split_scheme(host);
        if host.contains(':') {
            format!("{scheme}[{host}]:{port}")
        } else {
            format!("{scheme}{host}:{port}")
        }
    }

    pub fn try_split(text: &str, host: &mut String, port: &mut i32) -> bool {
        let (scheme, text) = Self::split_scheme(text.trim());
        *host = text.to_string();
        *port = 0;
        let mut port_text = String::new();
        if host.starts_with('[') {
            let Some(close) = host.find(']') else {
                return false;
            };
            if close + 1 < host.len() && host.as_bytes()[close + 1] != b':' {
                return false;
            }
            port_text = if close + 1 < host.len() {
                host[close + 2..].to_string()
            } else {
                String::new()
            };
            *host = host[1..close].to_string();
        } else if let Some(colon) = host.find(':')
            && Some(colon) == host.rfind(':')
        {
            port_text = host[colon + 1..].to_string();
            *host = host[..colon].to_string();
        }
        if !port_text.is_empty() {
            let parsed = if port_text.bytes().all(|digit| digit.is_ascii_digit()) {
                port_text.parse::<i32>().ok()
            } else {
                None
            };
            match parsed {
                Some(given) if given != 0 && given <= u16::MAX as i32 => *port = given,
                _ => return false,
            }
        }
        if host.is_empty() {
            return false;
        }
        host.insert_str(0, scheme);
        true
    }

    pub fn parse(text: &str) -> Option<(IpAddr, u32)> {
        if let Ok(address) = text.parse::<IpAddr>() {
            return Some((address, 0));
        }
        let (address, scope) = text.split_once('%')?;
        Some((
            IpAddr::V6(address.parse::<Ipv6Addr>().ok()?),
            scope.parse::<u32>().ok()?,
        ))
    }

    pub fn web_socket_url(host: &str, port: i32) -> String {
        let (scheme, host) = Self::split_scheme(host);
        let scheme = match scheme {
            "" if Self::page_is_secure() => "wss://",
            "" => "ws://",
            scheme => scheme,
        };
        let host = host
            .strip_prefix('[')
            .and_then(|bracketed| bracketed.strip_suffix(']'))
            .unwrap_or(host);
        format!("{scheme}{}/", Self::join(host, port))
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub(crate) fn page_is_secure() -> bool {
        false
    }

    #[cfg(target_arch = "wasm32")]
    pub(crate) fn page_is_secure() -> bool {
        let location =
            js_sys::Reflect::get(&js_sys::global(), &"location".into()).unwrap_or_default();
        js_sys::Reflect::get(&location, &"protocol".into())
            .ok()
            .and_then(|protocol| protocol.as_string())
            .as_deref()
            == Some("https:")
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub(crate) fn create_socket(
        kind: socket2::Type,
        protocol: socket2::Protocol,
    ) -> std::io::Result<DualSocket> {
        use socket2::{Domain, Socket};
        if let Ok(socket) = Socket::new(Domain::IPV6, kind, Some(protocol))
            && socket.set_only_v6(false).is_ok()
        {
            return Ok(DualSocket { socket, ipv6: true });
        }
        Ok(DualSocket {
            socket: Socket::new(Domain::IPV4, kind, Some(protocol))?,
            ipv6: false,
        })
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub(crate) fn any(socket: &DualSocket) -> IpAddr {
        if socket.ipv6 {
            IpAddr::V6(Ipv6Addr::UNSPECIFIED)
        } else {
            IpAddr::V4(std::net::Ipv4Addr::UNSPECIFIED)
        }
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub(crate) fn for_socket(ipv6: bool, address: IpAddr) -> IpAddr {
        match address {
            IpAddr::V4(ipv4) if ipv6 => IpAddr::V6(ipv4.to_ipv6_mapped()),
            _ => address,
        }
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub(crate) fn end_point(
        ipv6: bool,
        address: IpAddr,
        scope: u32,
        port: u16,
    ) -> std::net::SocketAddr {
        match Self::for_socket(ipv6, address) {
            IpAddr::V6(ipv6) => {
                std::net::SocketAddr::V6(std::net::SocketAddrV6::new(ipv6, port, 0, scope))
            }
            IpAddr::V4(ipv4) => std::net::SocketAddr::V4(std::net::SocketAddrV4::new(ipv4, port)),
        }
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub(crate) fn text(address: std::net::SocketAddr) -> String {
        match address {
            std::net::SocketAddr::V6(ipv6)
                if ipv6.scope_id() != 0 && ipv6.ip().to_ipv4_mapped().is_none() =>
            {
                format!("{}%{}", ipv6.ip(), ipv6.scope_id())
            }
            _ => Self::normalize(address.ip()).to_string(),
        }
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub(crate) fn exclusive_address_use(socket: &socket2::Socket) {
        #[cfg(windows)]
        {
            use std::os::windows::io::AsRawSocket;
            use windows_sys::Win32::Networking::WinSock::{
                SO_EXCLUSIVEADDRUSE, SOL_SOCKET, setsockopt,
            };
            let enabled: i32 = 1;
            unsafe {
                setsockopt(
                    socket.as_raw_socket() as usize,
                    SOL_SOCKET,
                    SO_EXCLUSIVEADDRUSE,
                    &enabled as *const i32 as *const u8,
                    size_of::<i32>() as i32,
                );
            }
        }
        #[cfg(not(windows))]
        let _ = socket;
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub(crate) fn discovery_groups(ipv6: bool) -> Vec<(Ipv6Addr, u32)> {
        let mut groups = Vec::new();
        if !ipv6 {
            return groups;
        }
        let group = crate::Protocol::DISCOVERY_GROUP
            .parse::<Ipv6Addr>()
            .expect("the discovery group is an IPv6 address");
        for adapter in if_addrs::get_if_addrs().unwrap_or_default() {
            if let (true, if_addrs::IfAddr::V6(_), Some(index)) =
                (adapter.is_oper_up(), &adapter.addr, adapter.index)
                && !groups.contains(&(group, index))
            {
                groups.push((group, index));
            }
        }
        groups
    }
}
