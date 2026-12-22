use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonGoTradelanePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub ship: Cell<ObjectId>,
    pub first_ring: Cell<ObjectId>,
    pub second_ring: Cell<ObjectId>,
    pub instant: Cell<bool>,
}

impl CommonGoTradelanePacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            ship: Cell::new(ObjectId::none()),
            first_ring: Cell::new(ObjectId::none()),
            second_ring: Cell::new(ObjectId::none()),
            instant: Cell::new(false),
        });
        packet.set_type(PacketType::GoTradelane);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonGoTradelanePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.ship.get())
            || !self.write_id(&self.first_ring.get())
            || !self.write_id(&self.second_ring.get())
            || !self.write_bool(self.instant.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.ship, |value| self.read_id(value))
            || !read_cell(&self.first_ring, |value| self.read_id(value))
            || !read_cell(&self.second_ring, |value| self.read_id(value))
            || !read_cell(&self.instant, |value| self.read_bool(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
