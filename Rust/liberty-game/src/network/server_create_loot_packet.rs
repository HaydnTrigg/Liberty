use crate::common::Archetype;
use crate::common::ArchetypeId;
use crate::common::ObjectId;
use crate::common::StringId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketQuaternion;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::PacketVector;
use crate::network::read_cell;
use crate::server::space::LootKind;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerCreateLootPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub owner_id: Cell<ObjectId>,
    pub reason: Cell<LootKind>,
    pub items: RefCell<Vec<ServerCreateLootPacketItem>>,
}

impl ServerCreateLootPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            owner_id: Cell::new(ObjectId::none()),
            reason: Cell::new(LootKind::None),
            items: RefCell::new(Vec::new()),
        });
        packet.set_type(PacketType::CreateLoot);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add_item(&self, item: ServerCreateLootPacketItem) {
        self.items.borrow_mut().push(item);
    }
}

impl Packet for ServerCreateLootPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let items = self.items.borrow().clone();
        let count = items.len() as u8;
        if !self.begin_write(max_size)
            || !self.write_id(&self.owner_id.get())
            || !self.write_byte(self.reason.get().0 as u8)
            || !self.write_byte(count)
        {
            return PacketResult::WriteFailed;
        }

        if count > 0 {
            for item in &items {
                if !self.write_id(&item.id)
                    || !self
                        .write_u_int16(Archetype::large_id_to_small_id(item.contents_archetype_id))
                    || !self.write_single(item.contents_hit_points)
                    || !self.write_u_int16(item.units)
                    || !self.write_u_int16(Archetype::large_id_to_small_id(item.archetype_id))
                    || !self.write_single(item.hit_points)
                    || !self.write_u_int32(item.name.0)
                    || !self.write_vector(item.position)
                    || !self.write_bool(item.flagged)
                    || !self.write_bool(item.temporary)
                {
                    return PacketResult::WriteFailed;
                }
            }
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut reason = 0u8;
        let mut count = 0u8;
        if !read_cell(&self.owner_id, |value| self.read_id(value))
            || !self.read_byte(&mut reason)
            || !self.read_byte(&mut count)
        {
            return self.cursor().error.get();
        }

        for _ in 0..count as u32 {
            let mut item = ServerCreateLootPacketItem::new();
            let mut small_contents_id = 0u16;
            let mut small_archetype_id = 0u16;
            if !self.read_id(&mut item.id)
                || !self.read_u_int16(&mut small_contents_id)
                || !self.read_single(&mut item.contents_hit_points)
                || !self.read_u_int16(&mut item.units)
                || !self.read_u_int16(&mut small_archetype_id)
                || !self.read_single(&mut item.hit_points)
                || !self.read_enum(&mut item.name)
                || !self.read_vector(&mut item.position)
                || !self.read_bool(&mut item.flagged)
                || !self.read_bool(&mut item.temporary)
            {
                return self.cursor().error.get();
            }
            item.contents_archetype_id = Archetype::small_id_to_large_id(small_contents_id);
            item.archetype_id = Archetype::small_id_to_large_id(small_archetype_id);
            self.items.borrow_mut().push(item);
        }
        self.reason.set(LootKind(reason as u32));
        self.end_read(read)
    }
}

#[derive(Clone, Copy, Default)]
pub struct ServerCreateLootPacketItem {
    pub id: ObjectId,
    pub contents_archetype_id: ArchetypeId,
    pub contents_hit_points: f32,
    pub units: u16,
    pub archetype_id: ArchetypeId,
    pub hit_points: f32,
    pub name: StringId,
    pub position: PacketVector,
    pub velocity: PacketVector,
    pub orientation: PacketQuaternion,
    pub flagged: bool,
    pub temporary: bool,
}

impl ServerCreateLootPacketItem {
    pub fn new() -> Self {
        Self {
            id: ObjectId::none(),
            contents_archetype_id: ArchetypeId::none(),
            contents_hit_points: 0.0,
            units: 0,
            archetype_id: ArchetypeId::none(),
            hit_points: 0.0,
            name: StringId::None,
            position: PacketVector::default(),
            velocity: PacketVector::default(),
            orientation: PacketQuaternion::new(),
            flagged: false,
            temporary: false,
        }
    }
}
