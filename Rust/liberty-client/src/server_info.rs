use liberty_network::Guid;
use liberty_network::ListedServer;
use liberty_network::NetworkAddress;
use std::cell::Cell;
use std::cell::RefCell;
use std::net::IpAddr;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SERVER_INFO_CREATED_COUNT: Cell<i64> = const { Cell::new(0) };
}

pub struct ServerInfo {
    pub this: Weak<Self>,
    pub creation_order: i64,
    pub address: RefCell<String>,
    pub fallback_address: RefCell<String>,
    pub guid: Cell<Guid>,
    pub port: Cell<u32>,
    pub ports: RefCell<Vec<u32>>,
    pub web_socket_port: Cell<u32>,
    pub web_socket_secure: Cell<bool>,
    pub valid: Cell<bool>,
    pub ping: Cell<u32>,
    pub enumeration_time: Cell<i64>,
    pub enumerations_sent: Cell<u32>,
    pub enumerating: Cell<bool>,
    pub lan: Cell<bool>,
    pub name: RefCell<String>,
    pub description: RefCell<String>,
    pub key: RefCell<String>,
    pub players: Cell<u32>,
    pub max_players: Cell<u32>,
    pub version: Cell<u32>,
    pub id: Cell<u32>,
    pub requires_password: Cell<bool>,
    pub allow_new_players: Cell<bool>,
    pub allow_pvp: Cell<bool>,
    pub experimental: Cell<bool>,
}

impl ServerInfo {
    pub const PING_NO_ANSWER: u32 = 4294967295;
    pub const INVALID_ID: u32 = 4294967295;
    pub const PING_NOT_ASKED: u32 = 4294967294;
    pub fn new() -> Rc<Self> {
        let creation_order = SERVER_INFO_CREATED_COUNT.with(|count| {
            count.set(count.get() + 1);
            count.get()
        });
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            creation_order,
            address: RefCell::new(String::new()),
            fallback_address: RefCell::new(String::new()),
            guid: Cell::new(Guid::nil()),
            port: Cell::new(0),
            ports: RefCell::new(Vec::new()),
            web_socket_port: Cell::new(0),
            web_socket_secure: Cell::new(false),
            valid: Cell::new(false),
            ping: Cell::new(Self::PING_NOT_ASKED),
            enumeration_time: Cell::new(0),
            enumerations_sent: Cell::new(0),
            enumerating: Cell::new(false),
            lan: Cell::new(false),
            name: RefCell::new(String::new()),
            description: RefCell::new(String::new()),
            key: RefCell::new(String::new()),
            players: Cell::new(0),
            max_players: Cell::new(0),
            version: Cell::new(0),
            id: Cell::new(0),
            requires_password: Cell::new(false),
            allow_new_players: Cell::new(true),
            allow_pvp: Cell::new(true),
            experimental: Cell::new(false),
        })
    }
    pub fn listed(listed: ListedServer) -> Rc<Self> {
        let server = Self::new();
        server.valid.set(true);
        server.guid.set(listed.guid);
        server.port.set(listed.port as u32);
        server.ports.borrow_mut().push(listed.port as u32);
        *server.name.borrow_mut() = listed.name;
        *server.description.borrow_mut() = listed.description;
        server.players.set(listed.players.max(0) as u32);
        server.max_players.set(listed.max_players.max(0) as u32);
        server.requires_password.set(listed.has_password);
        server.allow_pvp.set(listed.allow_pvp);
        server.allow_new_players.set(listed.allow_new_players);
        server.experimental.set(listed.experimental);
        server.version.set(listed.version);
        server.id.set(listed.id);
        *server.key.borrow_mut() = listed.key;
        server.web_socket_port.set(listed.web_socket_port as u32);
        server.web_socket_secure.set(listed.web_socket_secure);
        server.set_address(listed.ipv4);
        server.set_address(listed.ipv6);
        server
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn parse_address(address: &str) -> Option<IpAddr> {
        NetworkAddress::parse(address).map(|(ip, _)| NetworkAddress::normalize(ip))
    }
    pub fn set_address(&self, address: String) {
        if address.is_empty() {
            return;
        }
        let ip = Self::parse_address(&address);
        let known = Self::parse_address(&self.address.borrow());
        if let (Some(known), Some(ip)) = (known, ip)
            && ip.is_ipv4() != known.is_ipv4()
        {
            if ip.is_ipv4() {
                *self.fallback_address.borrow_mut() = address;
                return;
            }
            let previous = self.address.borrow().clone();
            *self.fallback_address.borrow_mut() = previous;
        }
        *self.address.borrow_mut() = address;
    }
    pub fn hosts(&self) -> Vec<String> {
        let mut hosts = vec![self.address.borrow().clone()];
        let fallback = self.fallback_address.borrow().clone();
        if !fallback.is_empty() {
            hosts.push(fallback);
        }
        hosts
    }
    pub fn session_hosts(&self) -> Vec<String> {
        let hosts = self.hosts();
        if cfg!(target_arch = "wasm32") && self.web_socket_secure.get() {
            return hosts
                .into_iter()
                .map(|host| format!("wss://{host}"))
                .collect();
        }
        hosts
    }
    pub fn session_ports(&self) -> Vec<u32> {
        if cfg!(target_arch = "wasm32") && self.web_socket_port.get() != 0 {
            return vec![self.web_socket_port.get()];
        }
        if self.port.get() != 0 {
            return vec![self.port.get()];
        }
        self.ports.borrow().clone()
    }
    pub fn enumeration_ports(&self) -> Vec<u32> {
        if cfg!(target_arch = "wasm32") && self.web_socket_port.get() != 0 {
            return vec![self.web_socket_port.get()];
        }
        self.ports.borrow().clone()
    }
    pub fn duplicate(&self) -> Rc<ServerInfo> {
        let copy = ServerInfo::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<ServerInfo>) {
        if std::ptr::eq(self, &**other) {
            self.ports.borrow_mut().clear();
            return;
        }
        *self.address.borrow_mut() = other.address.borrow().clone();
        *self.fallback_address.borrow_mut() = other.fallback_address.borrow().clone();
        self.guid.set(other.guid.get());
        self.port.set(other.port.get());
        *self.ports.borrow_mut() = other.ports.borrow().clone();
        self.web_socket_port.set(other.web_socket_port.get());
        self.web_socket_secure.set(other.web_socket_secure.get());
        self.valid.set(other.valid.get());
        self.ping.set(other.ping.get());
        self.enumeration_time.set(other.enumeration_time.get());
        self.enumerations_sent.set(other.enumerations_sent.get());
        self.enumerating.set(other.enumerating.get());
        self.lan.set(other.lan.get());
        *self.name.borrow_mut() = other.name.borrow().clone();
        *self.description.borrow_mut() = other.description.borrow().clone();
        *self.key.borrow_mut() = other.key.borrow().clone();
        self.players.set(other.players.get());
        self.max_players.set(other.max_players.get());
        self.version.set(other.version.get());
        self.id.set(other.id.get());
        self.requires_password.set(other.requires_password.get());
        self.allow_new_players.set(other.allow_new_players.get());
        self.allow_pvp.set(other.allow_pvp.get());
        self.experimental.set(other.experimental.get());
    }
}
