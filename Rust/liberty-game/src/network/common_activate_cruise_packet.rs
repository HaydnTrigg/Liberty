use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonActivateCruisePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub ship: Cell<ObjectId>,
    pub activate: Cell<bool>,
    pub disrupted: Cell<bool>,
}

impl CommonActivateCruisePacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            ship: Cell::new(ObjectId::none()),
            activate: Cell::new(false),
            disrupted: Cell::new(false),
        });
        packet.set_type(PacketType::ActivateCruise);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonActivateCruisePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.ship.get())
            || !self.write_bool(self.activate.get())
            || !self.write_bool(self.disrupted.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.ship, |value| self.read_id(value))
            || !read_cell(&self.activate, |value| self.read_bool(value))
            || !read_cell(&self.disrupted, |value| self.read_bool(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
