use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct UseItemPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub ship: Cell<ObjectId>,
    pub id: Cell<u16>,
    pub count: Cell<u16>,
}

impl UseItemPacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::UseItem),
            ship: Cell::new(Default::default()),
            id: Cell::new(Default::default()),
            count: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for UseItemPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.ship, |value| self.transfer_id(value));
        transfer_cell(&self.id, |value| self.transfer_u16(value));
        transfer_cell(&self.count, |value| self.transfer_u16(value));
    }
}
