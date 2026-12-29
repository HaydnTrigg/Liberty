use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use crate::server::LoginResponseCode;
use crate::server::SessionSettings;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LoginResponsePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub result: Cell<LoginResponseCode>,
    pub session: Cell<SessionSettings>,
}

impl LoginResponsePacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::LoginResponse),
            result: Cell::new(Default::default()),
            session: Cell::new(SessionSettings::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for LoginResponsePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.result, |value| self.transfer_enum(value));
        transfer_cell(&self.session, |session| session.transfer(self));
    }
}
