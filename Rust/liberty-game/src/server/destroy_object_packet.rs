use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use crate::server::DestroyType;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct DestroyObjectPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub id: Cell<ObjectId>,
    pub destruction: Cell<DestroyType>,
}

impl DestroyObjectPacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::DestroyObject),
            id: Cell::new(Default::default()),
            destruction: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for DestroyObjectPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.id, |value| self.transfer_id(value));
        transfer_cell(&self.destruction, |value| self.transfer_enum(value));
    }
}
