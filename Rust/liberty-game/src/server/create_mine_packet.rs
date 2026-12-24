use crate::common::ArchetypeId;
use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use glam::{Quat, Vec3};
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CreateMinePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub id: Cell<ObjectId>,
    pub archetype_id: Cell<ArchetypeId>,
    pub owner_id: Cell<ObjectId>,
    pub launcher_id: Cell<u16>,
    pub position: Cell<Vec3>,
    pub orientation: Cell<Quat>,
    pub velocity: Cell<Vec3>,
    pub angular_velocity: Cell<Vec3>,
}

impl CreateMinePacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::CreateMine),
            id: Cell::new(Default::default()),
            archetype_id: Cell::new(Default::default()),
            owner_id: Cell::new(Default::default()),
            launcher_id: Cell::new(0),
            position: Cell::new(Vec3::default()),
            orientation: Cell::new(Quat::IDENTITY),
            velocity: Cell::new(Vec3::default()),
            angular_velocity: Cell::new(Vec3::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CreateMinePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        if self.packet_base().r#type.get() == PacketType::CreateMine {
            transfer_cell(&self.id, |value| self.transfer_id(value));
            transfer_cell(&self.archetype_id, |value| self.transfer_small(value));
            transfer_cell(&self.owner_id, |value| self.transfer_id(value));
            transfer_cell(&self.launcher_id, |value| self.transfer_u16(value));
            transfer_cell(&self.position, |value| self.transfer_vector(value));
            return;
        }
        transfer_cell(&self.archetype_id, |value| self.transfer_id(value));
        transfer_cell(&self.id, |value| self.transfer_id(value));
        transfer_cell(&self.owner_id, |value| self.transfer_id(value));
        transfer_cell(&self.launcher_id, |value| self.transfer_u16(value));
        transfer_cell(&self.orientation, |value| self.transfer_quaternion(value));
        transfer_cell(&self.position, |value| self.transfer_vector(value));
        transfer_cell(&self.velocity, |value| self.transfer_vector(value));
        transfer_cell(&self.angular_velocity, |value| self.transfer_vector(value));
    }
}
