use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use glam::{Quat, Vec3};
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SetCameraPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub position: Cell<Vec3>,
    pub orientation: Cell<Quat>,
}

impl SetCameraPacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::SetCamera),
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

impl Packet for SetCameraPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.position, |value| self.transfer_vector(value));
        transfer_cell(&self.orientation, |value| self.transfer_quaternion(value));
    }
}
