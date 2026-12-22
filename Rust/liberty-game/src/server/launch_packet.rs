use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LaunchPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub ship: Cell<ObjectId>,
    pub dock_object: Cell<ObjectId>,
    pub dock_index: Cell<u32>,
    pub orientation: Cell<Quaternion>,
    pub position: Cell<Vector>,
}

impl LaunchPacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::Launch),
            ship: Cell::new(Default::default()),
            dock_object: Cell::new(Default::default()),
            dock_index: Cell::new(Default::default()),
            orientation: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for LaunchPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.ship, |value| self.transfer_id(value));
        transfer_cell(&self.dock_object, |value| self.transfer_id(value));
        transfer_cell(&self.dock_index, |value| self.transfer_u32(value));
        transfer_cell(&self.position, |value| self.transfer_vector(value));
        transfer_cell(&self.orientation, |value| self.transfer_quaternion(value));
    }
}
