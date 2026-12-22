use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientBadlandsObjectCollisionPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub object: Cell<ObjectId>,
    pub mine: Cell<ObjectId>,
}

impl ClientBadlandsObjectCollisionPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            object: Cell::new(ObjectId::none()),
            mine: Cell::new(ObjectId::none()),
        });
        packet.set_type(PacketType::BadlandsObjectCollision);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientBadlandsObjectCollisionPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.object.get())
            || !self.write_id(&self.mine.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.object, |value| self.read_id(value))
            || !read_cell(&self.mine, |value| self.read_id(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
