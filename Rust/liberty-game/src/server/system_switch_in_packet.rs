use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SystemSwitchInPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub ship: Cell<ObjectId>,
    pub gate_type: Cell<ObjectType>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Quaternion>,
}

impl SystemSwitchInPacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::SystemSwitchIn),
            ship: Cell::new(Default::default()),
            gate_type: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            orientation: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for SystemSwitchInPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.ship, |value| self.transfer_id(value));
        transfer_cell(&self.gate_type, |value| self.transfer_enum(value));
        transfer_cell(&self.position, |value| self.transfer_vector(value));
        transfer_cell(&self.orientation, |value| self.transfer_quaternion(value));
    }
}
