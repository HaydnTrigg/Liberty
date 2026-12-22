use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CharacterSelectVerifiedPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub vibe: Cell<u32>,
    pub accepted: Cell<bool>,
}

impl CharacterSelectVerifiedPacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::CharacterSelectVerified),
            vibe: Cell::new(Default::default()),
            accepted: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CharacterSelectVerifiedPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.vibe, |value| self.transfer_u32(value));
        transfer_cell(&self.accepted, |value| self.transfer_bool(value));
    }
}
