use crate::common::BaseId;
use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LandPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub ship: Cell<ObjectId>,
    pub dock_object: Cell<ObjectId>,
    pub base_2: Cell<BaseId>,
}

impl LandPacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::Land),
            ship: Cell::new(Default::default()),
            dock_object: Cell::new(Default::default()),
            base_2: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for LandPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.ship, |value| self.transfer_id(value));
        transfer_cell(&self.dock_object, |value| self.transfer_id(value));
        transfer_cell(&self.base_2, |value| self.transfer_id(value));
    }
}
