use crate::common::ArchetypeId;
use crate::common::ObjectId;
use crate::common::SubObjectIds;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientMunitionCollisionPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub munition: Cell<ArchetypeId>,
    pub attacker: Cell<ObjectId>,
    pub target: Cell<ObjectId>,
    pub sub_object: Cell<u16>,
}

impl ClientMunitionCollisionPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            munition: Cell::new(ArchetypeId::none()),
            attacker: Cell::new(ObjectId::none()),
            target: Cell::new(ObjectId::none()),
            sub_object: Cell::new(SubObjectIds::NONE),
        });
        packet.set_type(PacketType::MunitionCollision);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientMunitionCollisionPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.munition.get())
            || !self.write_id(&self.attacker.get())
            || !self.write_id(&self.target.get())
            || !self.write_u_int16(self.sub_object.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.munition, |value| self.read_id(value))
            || !read_cell(&self.attacker, |value| self.read_id(value))
            || !read_cell(&self.target, |value| self.read_id(value))
            || !read_cell(&self.sub_object, |value| self.read_u_int16(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
