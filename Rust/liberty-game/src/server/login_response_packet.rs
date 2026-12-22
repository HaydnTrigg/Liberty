use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use crate::server::LoginResponseCode;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LoginResponsePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub result: Cell<LoginResponseCode>,
}

impl LoginResponsePacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::LoginResponse),
            result: Cell::new(Default::default()),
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
    }
}
