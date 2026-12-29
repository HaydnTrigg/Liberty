use crate::common::NetworkQuality;
use crate::server::IChatClient;
use crate::server::IClient;
use crate::server::SessionSettings;
use crate::server::StreamRanges;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ServerStartupInfo {
    pub this: Weak<Self>,
    pub client: RefCell<Option<Rc<dyn IClient>>>,
    pub chat_client: RefCell<Option<Rc<dyn IChatClient>>>,
    pub ini_path: RefCell<String>,
    pub port: Cell<i32>,
    pub allow_new_players: Cell<bool>,
    pub multiple_characters: Cell<bool>,
    pub session: Cell<SessionSettings>,
    pub max_network_quality: Cell<NetworkQuality>,
    pub stream_ranges: Cell<StreamRanges>,
}

impl ServerStartupInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            client: RefCell::new(Default::default()),
            chat_client: RefCell::new(Default::default()),
            ini_path: RefCell::new("".to_string()),
            port: Cell::new(Default::default()),
            allow_new_players: Cell::new(Default::default()),
            multiple_characters: Cell::new(Default::default()),
            session: Cell::new(SessionSettings::default()),
            max_network_quality: Cell::new(NetworkQuality::High),
            stream_ranges: Cell::new(StreamRanges::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ServerStartupInfo> {
        let copy = ServerStartupInfo::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<ServerStartupInfo>) {
        let client = other.client.borrow().clone();
        *self.client.borrow_mut() = client;
        let chat_client = other.chat_client.borrow().clone();
        *self.chat_client.borrow_mut() = chat_client;
        let ini_path = other.ini_path.borrow().clone();
        *self.ini_path.borrow_mut() = ini_path;
        self.port.set(other.port.get());
        self.allow_new_players.set(other.allow_new_players.get());
        self.multiple_characters
            .set(other.multiple_characters.get());
        self.session.set(other.session.get());
        self.max_network_quality
            .set(other.max_network_quality.get());
        self.stream_ranges.set(other.stream_ranges.get());
    }
    pub fn zero(&self) {
        *self.client.borrow_mut() = None;
        *self.chat_client.borrow_mut() = None;
        *self.ini_path.borrow_mut() = String::new();
        self.port.set(0);
        self.allow_new_players.set(false);
        self.multiple_characters.set(false);
        self.session.set(SessionSettings::default());
        self.max_network_quality.set(NetworkQuality::Low);
        self.stream_ranges.set(StreamRanges::default());
    }
}
