use crate::common::Archetype;
use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CollisionGroupState;
use crate::common::ObjectId;
use crate::common::ShieldState;
use crate::network::EquipItemFlags;
use crate::network::HardpointNames;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketCostume;
use crate::network::PacketEquipItem;
use crate::network::PacketEquipList;
use crate::network::PacketQuaternion;
use crate::network::PacketVector;
use crate::network::read_cell;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct CreateObjectPacketBase {
    pub base: PacketBase,
    pub id: Cell<ObjectId>,
    pub archetype_id: Cell<ArchetypeId>,
    pub base_2: Cell<BaseId>,
    pub reputation: Cell<i32>,
    pub costume: Rc<PacketCostume>,
    pub voice_id: Cell<u32>,
    pub position: Cell<PacketVector>,
    pub orientation: Cell<PacketQuaternion>,
    pub hit_points: Cell<i32>,
    pub shield: Cell<Option<ShieldState>>,
    pub loadout: Cell<u32>,
    pub equipment: Rc<PacketEquipList>,
    pub groups: RefCell<Vec<CollisionGroupState>>,
}

impl CreateObjectPacketBase {
    pub fn new() -> Self {
        Self {
            base: PacketBase::new(),
            id: Cell::new(ObjectId::none()),
            archetype_id: Cell::new(ArchetypeId::none()),
            base_2: Cell::new(BaseId::none()),
            reputation: Cell::new(0),
            costume: PacketCostume::new(),
            voice_id: Cell::new(0),
            position: Cell::new(PacketVector::default()),
            orientation: Cell::new(PacketQuaternion::new()),
            hit_points: Cell::new(0),
            shield: Cell::new(None),
            loadout: Cell::new(0),
            equipment: PacketEquipList::new(),
            groups: RefCell::new(Vec::new()),
        }
    }
    pub fn pack_fraction(value: f64) -> u8 {
        PacketBase::truncate(value * 255.0) as u8
    }
    pub fn unpack_fraction(value: u8) -> f64 {
        value as f64 * (1.0 / 255.0)
    }
}

impl Default for CreateObjectPacketBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait CreateObjectPacket: Packet {
    fn create_object_packet_base(&self) -> &CreateObjectPacketBase;
    fn create_object_packet_rc(&self) -> Rc<dyn CreateObjectPacket>;
    fn serialize_object(&self) -> bool {
        let object = self.create_object_packet_base();
        let hit_points = object.hit_points.get() as f32;
        let max_hit_points = Archetype::get_max_hit_points(object.archetype_id.get());
        let health = if max_hit_points != 0 {
            CreateObjectPacketBase::pack_fraction(hit_points as f64 / max_hit_points as f64)
        } else {
            0
        };

        let costume = &object.costume;
        let accessories = costume.accessory_count.get() as u8;
        let orientation = object.orientation.get();
        if !self.write_u_int32(object.id.get().value)
            || !self.write_u_int16(Archetype::large_id_to_small_id(object.archetype_id.get()))
            || !self.write_u_int32(object.base_2.get().value)
            || !self.write_int32(object.reputation.get())
            || !self.write_u_int32(costume.body.get())
            || !self.write_u_int32(costume.head.get())
            || !self.write_byte(accessories)
            || !self.write_u_int32s(&costume.accessories.borrow(), costume.accessory_count.get())
            || !self.write_u_int32(object.voice_id.get())
            || !self.write_vector(object.position.get())
            || !self.write_s_byte(PacketBase::pack_unit(orientation.x))
            || !self.write_s_byte(PacketBase::pack_unit(orientation.y))
            || !self.write_s_byte(PacketBase::pack_unit(orientation.z))
            || !self.write_s_byte(PacketBase::pack_unit(orientation.w))
            || !self.write_byte(health)
        {
            return false;
        }

        let items = object.equipment.get_items();
        if !self.write_u_int16(items.len() as u16) {
            return false;
        }
        for item in &items {
            let mut flags = EquipItemFlags::default();
            let mut hardpoint_id = 0u8;
            if item.equipped.get() {
                flags |= EquipItemFlags::Equipped;
            }
            if item.count.get() > u8::MAX as i32 {
                flags |= EquipItemFlags::CountInt;
            }
            if item.sub_object_id.get() > u8::MAX as u16 {
                flags |= EquipItemFlags::IdShort;
            }
            let hardpoint = item.hardpoint.borrow().clone();
            match &hardpoint {
                None => flags |= EquipItemFlags::Internal,
                Some(name) => {
                    hardpoint_id = HardpointNames::id_of(Some(name)) as u8;
                    if hardpoint_id == 0 {
                        flags |= EquipItemFlags::HardpointName;
                    }
                }
            }
            if item.count.get() == 1 {
                flags |= EquipItemFlags::One;
            }
            if item.status.get() == 1.0 {
                flags |= EquipItemFlags::FullStatus;
            }

            if !self.write_byte(flags.bits()) {
                return false;
            }

            if !flags.contains(EquipItemFlags::One) {
                let count_written = if flags.contains(EquipItemFlags::CountInt) {
                    self.write_int32(item.count.get())
                } else {
                    self.write_byte(item.count.get() as u8)
                };
                if !count_written {
                    return false;
                }
            }

            if !flags.contains(EquipItemFlags::FullStatus)
                && !self.write_byte(CreateObjectPacketBase::pack_fraction(
                    item.status.get() as f64
                ))
            {
                return false;
            }

            if !self.write_u_int16(Archetype::large_id_to_small_id(item.archetype_id.get())) {
                return false;
            }

            let id_written = if flags.contains(EquipItemFlags::IdShort) {
                self.write_u_int16(item.sub_object_id.get())
            } else {
                self.write_byte(item.sub_object_id.get() as u8)
            };
            if !id_written {
                return false;
            }

            if !flags.contains(EquipItemFlags::Internal) {
                let terminated = PacketBase::terminated_ansi(hardpoint.as_deref());
                let hardpoint_written = if flags.contains(EquipItemFlags::HardpointName) {
                    self.write_byte(terminated.len() as u8)
                        && self.write_bytes(&terminated, terminated.len() as u32)
                } else {
                    self.write_byte(hardpoint_id)
                };
                if !hardpoint_written {
                    return false;
                }
            }
        }

        let groups = object.groups.borrow().clone();
        if !self.write_byte(groups.len() as u8) {
            return false;
        }
        for group in &groups {
            if !self.write_byte(group.id as u8)
                || !self.write_byte(CreateObjectPacketBase::pack_fraction(group.health as f64))
            {
                return false;
            }
        }
        let shield = object.shield.get();
        self.write_bool(shield.is_some())
            && shield.is_none_or(|shield| {
                self.write_single(shield.hit_points)
                    && self.write_single(shield.rebuild_time_left.unwrap_or(-1.0))
            })
    }
    fn deserialize_object(&self) -> bool {
        let object = self.create_object_packet_base();
        let mut small_archetype_id = 0u16;
        let mut accessories = 0u8;
        let mut id = object.id.get().value;
        let id_read = self.read_u_int32(&mut id);
        object.id.set(ObjectId::new(id));
        if !id_read || !self.read_u_int16(&mut small_archetype_id) {
            return false;
        }
        object
            .archetype_id
            .set(Archetype::small_id_to_large_id(small_archetype_id));

        let costume = &object.costume;
        costume.left_hand.set(0);
        costume.right_hand.set(0);
        let mut base = object.base_2.get().value;
        let base_read = self.read_u_int32(&mut base);
        object.base_2.set(BaseId::new(base));
        if !base_read
            || !read_cell(&object.reputation, |value| self.read_int32(value))
            || !read_cell(&costume.body, |value| self.read_u_int32(value))
            || !read_cell(&costume.head, |value| self.read_u_int32(value))
            || !self.read_byte(&mut accessories)
        {
            return false;
        }
        costume.accessory_count.set(accessories as u32);
        if accessories > 0 {
            let mut array = costume.accessories.borrow().clone();
            let read = self.read_u_int32_array(&mut array, accessories as u32);
            *costume.accessories.borrow_mut() = array;
            if !read {
                return false;
            }
        }

        let (mut x, mut y, mut z, mut w) = (0i8, 0i8, 0i8, 0i8);
        let mut health = 0u8;
        if !read_cell(&object.voice_id, |value| self.read_u_int32(value))
            || !read_cell(&object.position, |value| self.read_vector(value))
            || !self.read_s_byte(&mut x)
            || !self.read_s_byte(&mut y)
            || !self.read_s_byte(&mut z)
            || !self.read_s_byte(&mut w)
            || !self.read_byte(&mut health)
        {
            return false;
        }
        let mut orientation = object.orientation.get();
        orientation.x = PacketBase::unpack_unit(x);
        orientation.y = PacketBase::unpack_unit(y);
        orientation.z = PacketBase::unpack_unit(z);
        orientation.w = PacketBase::unpack_unit(w);
        object.orientation.set(orientation);
        object.hit_points.set(PacketBase::truncate(
            Archetype::get_max_hit_points(object.archetype_id.get()) as f64
                * CreateObjectPacketBase::unpack_fraction(health),
        ) as i32);

        let mut count = 0u16;
        if !self.read_u_int16(&mut count) {
            return false;
        }
        for _ in 0..count {
            let item = PacketEquipItem::new();

            let mut flag_byte = 0u8;
            if !self.read_byte(&mut flag_byte) {
                return false;
            }
            let flags = EquipItemFlags(flag_byte);
            item.equipped.set(flags.contains(EquipItemFlags::Equipped));

            if flags.contains(EquipItemFlags::One) {
                item.count.set(1);
            } else {
                let count_read = if flags.contains(EquipItemFlags::CountInt) {
                    read_cell(&item.count, |value| self.read_int32(value))
                } else {
                    read_cell(&item.count, |value| self.read_byte_i32(value))
                };
                if !count_read {
                    return false;
                }
            }

            if flags.contains(EquipItemFlags::FullStatus) {
                item.status.set(1.0);
            } else {
                let mut status = 0u8;
                if !self.read_byte(&mut status) {
                    return false;
                }
                item.status
                    .set(CreateObjectPacketBase::unpack_fraction(status) as f32);
            }

            let mut small_item_archetype_id = 0u16;
            if !self.read_u_int16(&mut small_item_archetype_id) {
                return false;
            }
            item.archetype_id
                .set(Archetype::small_id_to_large_id(small_item_archetype_id));

            let id_read = if flags.contains(EquipItemFlags::IdShort) {
                read_cell(&item.sub_object_id, |value| self.read_u_int16(value))
            } else {
                read_cell(&item.sub_object_id, |value| self.read_byte_u16(value))
            };
            if !id_read {
                return false;
            }

            if !flags.contains(EquipItemFlags::Internal) {
                if flags.contains(EquipItemFlags::HardpointName) {
                    let mut length = 0u8;
                    if !self.read_byte(&mut length) {
                        return false;
                    }
                    let mut hardpoint = item.hardpoint.borrow().clone();
                    let read = self.read_terminated_ansi(&mut hardpoint, length as u32);
                    *item.hardpoint.borrow_mut() = hardpoint;
                    if !read {
                        return false;
                    }
                } else {
                    let mut hardpoint_id = 0u8;
                    if !self.read_byte(&mut hardpoint_id) {
                        return false;
                    }
                    if let Some(name) = HardpointNames::name_of(hardpoint_id as u32) {
                        PacketEquipItem::set_hardpoint(&item, &name);
                    }
                }
            }
            object.equipment.add(&item);
        }

        let mut group_count = 0u8;
        if !self.read_byte(&mut group_count) {
            return false;
        }
        for _ in 0..group_count as u32 {
            let mut group_id = 0u8;
            let mut group_health = 0u8;
            if !self.read_byte(&mut group_id) || !self.read_byte(&mut group_health) {
                return false;
            }
            let group = CollisionGroupState {
                id: group_id as u16,
                health: CreateObjectPacketBase::unpack_fraction(group_health) as f32,
            };
            object.groups.borrow_mut().push(group);
        }
        let mut has_shield = false;
        if !self.read_bool(&mut has_shield) {
            return false;
        }
        if has_shield {
            let (mut hit_points, mut rebuild_time_left) = (0.0, 0.0);
            if !self.read_single(&mut hit_points) || !self.read_single(&mut rebuild_time_left) {
                return false;
            }
            object.shield.set(Some(ShieldState {
                hit_points,
                rebuild_time_left: (rebuild_time_left >= 0.0).then_some(rebuild_time_left),
            }));
        }
        true
    }
}
