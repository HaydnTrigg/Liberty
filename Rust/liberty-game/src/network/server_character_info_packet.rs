use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CharacterId;
use crate::common::CollisionGroupState;
use crate::common::RoomId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketCostume;
use crate::network::PacketEquipItem;
use crate::network::PacketEquipList;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerCharacterInfoPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub failed_saves: Cell<u32>,
    pub characters: RefCell<Vec<Rc<ServerCharacterInfoPacketCharacter>>>,
}

impl ServerCharacterInfoPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            failed_saves: Cell::new(0),
            characters: RefCell::new(Vec::new()),
        });
        packet.set_type(PacketType::CharacterInfo);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_character(
        from: &Rc<ServerCharacterInfoPacketCharacter>,
    ) -> Rc<ServerCharacterInfoPacketCharacter> {
        let copy = ServerCharacterInfoPacketCharacter::new();
        *copy.id.borrow_mut() = from.id.borrow().clone();
        copy.is_new_game.set(from.is_new_game.get());
        copy.is_auto_save.set(from.is_auto_save.get());
        copy.in_use.set(from.in_use.get());
        copy.story.set(from.story.get());
        *copy.name.borrow_mut() = from.name.borrow().clone();
        *copy.description.borrow_mut() = from.description.borrow().clone();
        copy.description_string_id
            .set(from.description_string_id.get());
        copy.time_low.set(from.time_low.get());
        copy.time_high.set(from.time_high.get());
        copy.ship.set(from.ship.get());
        copy.money.set(from.money.get());
        copy.system.set(from.system.get());
        copy.base_2.set(from.base_2.get());
        copy.room.set(from.room.get());
        copy.voice.set(from.voice.get());
        copy.rank.set(from.rank.get());
        copy.hull_status.set(from.hull_status.get());
        *copy.comm_costume.borrow_mut() =
            PacketCostume::copy_of(from.comm_costume.borrow().as_ref());
        *copy.base_costume.borrow_mut() =
            PacketCostume::copy_of(from.base_costume.borrow().as_ref());
        copy.equipment.append_copies(&from.equipment);
        let groups = from.collision_groups.borrow().clone();
        copy.collision_groups.borrow_mut().extend(groups);
        copy
    }
    pub fn set_characters(&self, list: &[Rc<ServerCharacterInfoPacketCharacter>]) {
        for character in list {
            let copy = Self::copy_character(character);
            self.characters.borrow_mut().push(copy);
        }
    }
}

impl Packet for ServerCharacterInfoPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let characters = self.characters.borrow().clone();
        let count = characters.len() as u8;
        if !self.begin_write(max_size) || !self.write_byte(count) {
            return PacketResult::WriteFailed;
        }

        if count > 0 {
            for character in &characters {
                let file_name = character.id.borrow().get_bytes();
                let file_name_length = file_name.len() as u16;
                let name: Vec<u16> = character.name.borrow().encode_utf16().collect();
                let description: Vec<u16> = character.description.borrow().encode_utf16().collect();
                let name_length = name.len() as u16;
                let description_length = description.len() as u16;
                if !self.write_u_int16(file_name_length)
                    || !self.write_bytes(&file_name, file_name_length as u32)
                    || !self.write_bool(character.is_new_game.get())
                    || !self.write_bool(character.is_auto_save.get())
                    || !self.write_bool(character.in_use.get())
                    || !self.write_bool(character.story.get())
                    || !self.write_u_int16(name_length)
                    || !self.write_chars(&name, name_length as u32)
                    || !self.write_u_int16(description_length)
                    || !self.write_chars(&description, description_length as u32)
                    || !self.write_u_int32(character.description_string_id.get().0)
                    || !self.write_u_int32(character.time_high.get())
                    || !self.write_u_int32(character.time_low.get())
                    || !self.write_id(&character.ship.get())
                    || !self.write_u_int32(character.money.get())
                    || !self.write_id(&character.system.get())
                    || !self.write_id(&character.base_2.get())
                    || !self.write_id(&character.room.get())
                    || !self.write_u_int32(character.voice.get())
                    || !self.write_u_int32(character.rank.get())
                    || !self.write_single(character.hull_status.get())
                {
                    return PacketResult::WriteFailed;
                }

                let costumes = [
                    character.comm_costume.borrow().clone(),
                    character.base_costume.borrow().clone(),
                ];
                for costume in &costumes {
                    match costume {
                        None => {
                            if !self.write_bool(false) {
                                return PacketResult::WriteFailed;
                            }
                        }
                        Some(costume) => {
                            if !self.write_bool(true)
                                || !self.write_u_int32(costume.body.get())
                                || !self.write_u_int32(costume.head.get())
                                || !self.write_u_int32(costume.left_hand.get())
                                || !self.write_u_int32(costume.right_hand.get())
                                || !self.write_u_int32(costume.accessory_count.get())
                                || !self.write_u_int32s(
                                    &costume.accessories.borrow(),
                                    costume.accessory_count.get(),
                                )
                            {
                                return PacketResult::WriteFailed;
                            }
                        }
                    }
                }

                let items = character.equipment.get_items();
                if !self.write_byte(items.len() as u8) {
                    return PacketResult::WriteFailed;
                }
                for item in &items {
                    if !self.write_equip_item(item) {
                        return PacketResult::WriteFailed;
                    }
                }

                let groups = character.collision_groups.borrow().clone();
                if !self.write_u_int32(groups.len() as u32) {
                    return PacketResult::WriteFailed;
                }
                for group in &groups {
                    if !self.write_u_int16(group.id) || !self.write_single(group.health) {
                        return PacketResult::WriteFailed;
                    }
                }
            }
        }

        if !self.write_u_int32(self.failed_saves.get()) {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut count = 0u8;
        if !self.read_byte(&mut count) {
            return self.cursor().error.get();
        }

        for _ in 0..count as u32 {
            let character = ServerCharacterInfoPacketCharacter::new();

            let mut file_name_length = 0u16;
            if !self.read_u_int16(&mut file_name_length) {
                return self.cursor().error.get();
            }
            if file_name_length as i32 > CharacterId::MAX_FILE_NAME_LENGTH {
                return PacketResult::TooLong;
            }
            let mut file_name = vec![0u8; file_name_length as usize];
            if !self.read_bytes(&mut file_name, file_name_length as u32) {
                return self.cursor().error.get();
            }
            *character.id.borrow_mut() = CharacterId::from_bytes(&file_name);

            let mut name_length = 0u16;
            let mut description_length = 0u16;
            let mut name = character.name.borrow().clone();
            let mut description = character.description.borrow().clone();
            let result = read_cell(&character.is_new_game, |value| self.read_bool(value))
                && read_cell(&character.is_auto_save, |value| self.read_bool(value))
                && read_cell(&character.in_use, |value| self.read_bool(value))
                && read_cell(&character.story, |value| self.read_bool(value))
                && self.read_u_int16(&mut name_length)
                && self.read_chars(&mut name, name_length as u32)
                && self.read_u_int16(&mut description_length)
                && self.read_chars(&mut description, description_length as u32)
                && read_cell(&character.description_string_id, |value| {
                    self.read_enum(value)
                })
                && read_cell(&character.time_high, |value| self.read_u_int32(value))
                && read_cell(&character.time_low, |value| self.read_u_int32(value))
                && read_cell(&character.ship, |value| self.read_id(value))
                && read_cell(&character.money, |value| self.read_u_int32(value))
                && read_cell(&character.system, |value| self.read_id(value))
                && read_cell(&character.base_2, |value| self.read_id(value))
                && read_cell(&character.room, |value| self.read_id(value))
                && read_cell(&character.voice, |value| self.read_u_int32(value))
                && read_cell(&character.rank, |value| self.read_u_int32(value))
                && read_cell(&character.hull_status, |value| self.read_single(value));
            *character.name.borrow_mut() = name;
            *character.description.borrow_mut() = description;
            if !result {
                return self.cursor().error.get();
            }

            for costume_index in 0..2 {
                let mut has_costume = false;
                if !self.read_bool(&mut has_costume) {
                    return self.cursor().error.get();
                }
                if has_costume {
                    let costume = PacketCostume::new();
                    if costume_index == 0 {
                        *character.comm_costume.borrow_mut() = Some(costume.clone());
                    } else {
                        *character.base_costume.borrow_mut() = Some(costume.clone());
                    }
                    if !read_cell(&costume.body, |value| self.read_u_int32(value))
                        || !read_cell(&costume.head, |value| self.read_u_int32(value))
                        || !read_cell(&costume.left_hand, |value| self.read_u_int32(value))
                        || !read_cell(&costume.right_hand, |value| self.read_u_int32(value))
                        || !read_cell(&costume.accessory_count, |value| self.read_u_int32(value))
                    {
                        return self.cursor().error.get();
                    }
                    if costume.accessory_count.get() > 0 {
                        let mut accessories = costume.accessories.borrow().clone();
                        let read = self
                            .read_u_int32_array(&mut accessories, costume.accessory_count.get());
                        *costume.accessories.borrow_mut() = accessories;
                        if !read {
                            return self.cursor().error.get();
                        }
                    }
                }
            }

            let mut equipment_count = 0u8;
            if !self.read_byte(&mut equipment_count) {
                return self.cursor().error.get();
            }
            for _ in 0..equipment_count as u32 {
                let item = PacketEquipItem::new();
                if !self.read_equip_item(&item) {
                    return self.cursor().error.get();
                }
                character.equipment.add(&item);
            }

            let mut group_count = 0u32;
            if !self.read_u_int32(&mut group_count) {
                return self.cursor().error.get();
            }
            for _ in 0..group_count {
                let mut group = CollisionGroupState::default();
                if !self.read_u_int16(&mut group.id) || !self.read_single(&mut group.health) {
                    return self.cursor().error.get();
                }
                character.collision_groups.borrow_mut().push(group);
            }

            self.characters.borrow_mut().push(character);
        }

        if !read_cell(&self.failed_saves, |value| self.read_u_int32(value)) {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}

pub struct ServerCharacterInfoPacketCharacter {
    pub this: Weak<Self>,
    pub id: RefCell<CharacterId>,
    pub is_new_game: Cell<bool>,
    pub is_auto_save: Cell<bool>,
    pub in_use: Cell<bool>,
    pub story: Cell<bool>,
    pub name: RefCell<String>,
    pub description: RefCell<String>,
    pub description_string_id: Cell<StringId>,
    pub time_low: Cell<u32>,
    pub time_high: Cell<u32>,
    pub ship: Cell<ArchetypeId>,
    pub money: Cell<u32>,
    pub system: Cell<SystemId>,
    pub base_2: Cell<BaseId>,
    pub room: Cell<RoomId>,
    pub voice: Cell<u32>,
    pub rank: Cell<u32>,
    pub hull_status: Cell<f32>,
    pub equipment: Rc<PacketEquipList>,
    pub collision_groups: RefCell<Vec<CollisionGroupState>>,
    pub comm_costume: RefCell<Option<Rc<PacketCostume>>>,
    pub base_costume: RefCell<Option<Rc<PacketCostume>>>,
}

impl ServerCharacterInfoPacketCharacter {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: RefCell::new(CharacterId::new()),
            is_new_game: Cell::new(false),
            is_auto_save: Cell::new(false),
            in_use: Cell::new(false),
            story: Cell::new(true),
            name: RefCell::new(String::new()),
            description: RefCell::new(String::new()),
            description_string_id: Cell::new(StringId::None),
            time_low: Cell::new(0),
            time_high: Cell::new(0),
            ship: Cell::new(ArchetypeId::none()),
            money: Cell::new(0),
            system: Cell::new(SystemId::none()),
            base_2: Cell::new(BaseId::none()),
            room: Cell::new(RoomId::default()),
            voice: Cell::new(0),
            rank: Cell::new(0),
            hull_status: Cell::new(0.0),
            equipment: PacketEquipList::new(),
            collision_groups: RefCell::new(Vec::new()),
            comm_costume: RefCell::new(None),
            base_costume: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
