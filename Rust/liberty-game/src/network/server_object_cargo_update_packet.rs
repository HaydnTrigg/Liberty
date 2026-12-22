use crate::common::ArchetypeId;
use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerObjectCargoUpdatePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub object: Cell<ObjectId>,
    pub archetype_id: Cell<ArchetypeId>,
    pub id: Cell<u16>,
    pub count: Cell<u16>,
    pub status: Cell<f32>,
    pub temporary: Cell<bool>,
}

impl ServerObjectCargoUpdatePacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            object: Cell::new(ObjectId::none()),
            archetype_id: Cell::new(ArchetypeId::none()),
            id: Cell::new(0),
            count: Cell::new(1),
            status: Cell::new(1.0),
            temporary: Cell::new(false),
        });
        packet.set_type(PacketType::ObjectCargoUpdate);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerObjectCargoUpdatePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.object.get())
            || !self.write_id(&self.archetype_id.get())
            || !self.write_u_int16(self.id.get())
            || !self.write_u_int16(self.count.get())
            || !self.write_single(self.status.get())
            || !self.write_bool(self.temporary.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.object, |value| self.read_id(value))
            || !read_cell(&self.archetype_id, |value| self.read_id(value))
            || !read_cell(&self.id, |value| self.read_u_int16(value))
            || !read_cell(&self.count, |value| self.read_u_int16(value))
            || !read_cell(&self.status, |value| self.read_single(value))
            || !read_cell(&self.temporary, |value| self.read_bool(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
