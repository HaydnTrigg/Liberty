use crate::common::ObjectId;
use crate::common::SubObjectIds;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BurnFusePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub inflictor: Cell<ObjectId>,
    pub object: Cell<ObjectId>,
    pub fuse_id: Cell<u32>,
    pub sub_object: Cell<u16>,
    pub time: Cell<f32>,
    pub lifetime: Cell<f32>,
    pub ignite: Cell<bool>,
}

impl BurnFusePacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::BurnFuse),
            inflictor: Cell::new(Default::default()),
            object: Cell::new(Default::default()),
            fuse_id: Cell::new(Default::default()),
            sub_object: Cell::new(SubObjectIds::NONE),
            time: Cell::new(Default::default()),
            lifetime: Cell::new(-1.0),
            ignite: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for BurnFusePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.inflictor, |value| self.transfer_id(value));
        transfer_cell(&self.object, |value| self.transfer_id(value));
        transfer_cell(&self.fuse_id, |value| self.transfer_u32(value));
        transfer_cell(&self.sub_object, |value| self.transfer_u16(value));
        transfer_cell(&self.time, |value| self.transfer_f32(value));
        transfer_cell(&self.lifetime, |value| self.transfer_f32(value));
        transfer_cell(&self.ignite, |value| self.transfer_bool(value));
    }
}
