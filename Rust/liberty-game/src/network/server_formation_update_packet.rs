use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::PacketVector;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerFormationUpdatePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub ship: Cell<ObjectId>,
    pub offset: Cell<PacketVector>,
}

impl ServerFormationUpdatePacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            ship: Cell::new(ObjectId::none()),
            offset: Cell::new(PacketVector::default()),
        });
        packet.set_type(PacketType::FormationUpdate);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerFormationUpdatePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.ship.get())
            || !self.write_vector(self.offset.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.ship, |value| self.read_id(value))
            || !read_cell(&self.offset, |value| self.read_vector(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
