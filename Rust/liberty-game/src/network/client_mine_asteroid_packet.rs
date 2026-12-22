use crate::common::ArchetypeId;
use crate::common::SystemId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::PacketVector;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientMineAsteroidPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub system_id: Cell<SystemId>,
    pub position: Cell<PacketVector>,
    pub crate_id: Cell<ArchetypeId>,
    pub loot_id: Cell<ArchetypeId>,
    pub count: Cell<u32>,
}

impl ClientMineAsteroidPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            system_id: Cell::new(SystemId::none()),
            position: Cell::new(PacketVector::default()),
            crate_id: Cell::new(ArchetypeId::none()),
            loot_id: Cell::new(ArchetypeId::none()),
            count: Cell::new(0),
        });
        packet.set_type(PacketType::MineAsteroid);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientMineAsteroidPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.system_id.get())
            || !self.write_vector(self.position.get())
            || !self.write_id(&self.crate_id.get())
            || !self.write_id(&self.loot_id.get())
            || !self.write_u_int32(self.count.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.system_id, |value| self.read_id(value))
            || !read_cell(&self.position, |value| self.read_vector(value))
            || !read_cell(&self.crate_id, |value| self.read_id(value))
            || !read_cell(&self.loot_id, |value| self.read_id(value))
            || !read_cell(&self.count, |value| self.read_u_int32(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
