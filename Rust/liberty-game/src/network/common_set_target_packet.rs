use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonSetTargetPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub ship: Cell<ObjectId>,
    pub target: Cell<ObjectId>,
    pub slot: Cell<u16>,
    pub sub_object_id: Cell<u16>,
}

impl CommonSetTargetPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            ship: Cell::new(ObjectId::none()),
            target: Cell::new(ObjectId::none()),
            slot: Cell::new(0),
            sub_object_id: Cell::new(0),
        });
        packet.set_type(PacketType::SetTarget);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonSetTargetPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.ship.get())
            || !self.write_id(&self.target.get())
            || !self.write_u_int16(self.slot.get())
            || !self.write_u_int16(self.sub_object_id.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.ship, |value| self.read_id(value))
            || !read_cell(&self.target, |value| self.read_id(value))
            || !read_cell(&self.slot, |value| self.read_u_int16(value))
            || !read_cell(&self.sub_object_id, |value| self.read_u_int16(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
