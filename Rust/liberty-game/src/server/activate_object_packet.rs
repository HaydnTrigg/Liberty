use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ActivateObjectPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub id: Cell<ObjectId>,
    pub active: Cell<bool>,
    pub dock_point_or_ship: Cell<u32>,
}

impl ActivateObjectPacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::ActivateObject),
            id: Cell::new(Default::default()),
            active: Cell::new(Default::default()),
            dock_point_or_ship: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ActivateObjectPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.id, |value| self.transfer_id(value));
        transfer_cell(&self.active, |value| self.transfer_bool(value));
        transfer_cell(&self.dock_point_or_ship, |value| self.transfer_u32(value));
    }
}
