use crate::common::CharacterProperties;
use crate::common::Costume;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerGameflowUpdateCharacterPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub character: Rc<CharacterProperties>,
}

impl ServerGameflowUpdateCharacterPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            character: CharacterProperties::new(),
        });
        packet.set_type(PacketType::GameflowUpdateCharacter);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerGameflowUpdateCharacterPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size) {
            return PacketResult::WriteFailed;
        }

        let size_at = self.cursor().position.get();
        let character = &self.character;
        let costume = character.costume.borrow().clone();
        let name = character.name.borrow().clone();
        let script = character.script.borrow().clone();
        let placement = character.placement.borrow().clone();
        if !self.write_u_int32(0)
            || !self.write_u_int32(character.id.get())
            || !self.write_id(&character.client.get())
            || !self.write_id(&character.room.get())
            || !self.write_u_int32(character.individual_name.get().0)
            || !self.write_id(&character.affiliation.get())
            || !self.write_wide_text(&name)
            || !self.write_u_int32(costume.head)
            || !self.write_u_int32(costume.body)
            || !self.write_u_int32(costume.left_hand)
            || !self.write_u_int32(costume.right_hand)
            || !self.write_int32(costume.accessory_count())
            || !self.write_u_int32s(&costume.accessories(), costume.accessory_count() as u32)
            || !self.write_ansi_text(&script)
            || !self.write_int32(character.behavior.get())
            || !self.write_ansi_text(&placement)
            || !self.write_int32(character.occupancy.get() as i32)
            || !self.write_int32(character.posture.get() as i32)
            || !self.write_u_int32(character.voice.get())
        {
            return PacketResult::WriteFailed;
        }
        self.write_size_at(size_at);
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut size = 0u32;
        if !self.read_u_int32(&mut size) || !self.can_read(size as u64) {
            return self.cursor().error.get();
        }

        let end = self.cursor().size.get().wrapping_add(size);
        let character = &self.character;
        let mut costume = character.costume.borrow().clone();
        let mut accessory_count = 0u32;
        let mut name = character.name.borrow().clone();
        let result = read_cell(&character.id, |value| self.read_u_int32(value))
            && read_cell(&character.client, |value| self.read_id(value))
            && read_cell(&character.room, |value| self.read_id(value))
            && read_cell(&character.individual_name, |value| self.read_enum(value))
            && read_cell(&character.affiliation, |value| self.read_id(value))
            && {
                let read = self.read_wide_text(&mut name);
                *character.name.borrow_mut() = name;
                read
            }
            && self.read_u_int32(&mut costume.head)
            && self.read_u_int32(&mut costume.body)
            && self.read_u_int32(&mut costume.left_hand)
            && self.read_u_int32(&mut costume.right_hand)
            && self.read_u_int32(&mut accessory_count);
        *character.costume.borrow_mut() = costume.clone();
        if !result {
            return self.cursor().error.get();
        }
        if accessory_count > Costume::MAX_ACCESSORIES as u32 {
            return PacketResult::TooLong;
        }
        let mut accessory_ids = vec![0u32; accessory_count as usize];
        let accessories_read = self.read_u_int32s(&mut accessory_ids, accessory_count);
        costume.set_accessories(&accessory_ids);
        *character.costume.borrow_mut() = costume;
        let mut script = character.script.borrow().clone();
        let mut placement = character.placement.borrow().clone();
        let result = accessories_read
            && {
                let read = self.read_ansi_text(&mut script);
                *character.script.borrow_mut() = script;
                read
            }
            && read_cell(&character.behavior, |value| self.read_int32(value))
            && {
                let read = self.read_ansi_text(&mut placement);
                *character.placement.borrow_mut() = placement;
                read
            }
            && read_cell(&character.occupancy, |value| self.read_enum(value))
            && read_cell(&character.posture, |value| self.read_enum(value))
            && read_cell(&character.voice, |value| self.read_u_int32(value));
        if !result {
            return self.cursor().error.get();
        }
        if self.cursor().size.get() != end {
            return PacketResult::InvalidArgument;
        }
        self.end_read(read)
    }
}
