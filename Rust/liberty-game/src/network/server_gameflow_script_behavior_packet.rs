use crate::common::ScriptBehavior;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerGameflowScriptBehaviorPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub behavior: Rc<ScriptBehavior>,
}

impl ServerGameflowScriptBehaviorPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            behavior: ScriptBehavior::new(),
        });
        packet.set_type(PacketType::GameflowScriptBehavior);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerGameflowScriptBehaviorPacket {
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
        let behavior = &self.behavior;
        if !self.write_u_int32(0)
            || !self.write_u_int32(behavior.id.get())
            || !self.write_id(&behavior.room.get())
            || !self.write_bool(behavior.place_entities.get())
            || !self.write_bool(behavior.autoplay.get())
            || !self.write_bool(behavior.skippable.get())
            || !self.write_id(&behavior.relocate_location.get())
            || !self.write_id(&behavior.start_room.get())
            || !self.write_bool(behavior.bind_character.get())
            || !self.write_int32(behavior.character_count.get())
        {
            return PacketResult::WriteFailed;
        }
        for character_index in 0..behavior.character_count.get() {
            let character = behavior.characters.borrow()[character_index as usize];
            let fixture = behavior.fixtures.borrow()[character_index as usize].clone();
            if !self.write_u_int32(character) || !self.write_ansi_text(&fixture) {
                return PacketResult::WriteFailed;
            }
        }
        if !self.write_int32(behavior.script_line_count.get()) {
            return PacketResult::WriteFailed;
        }
        for string_index in 0..behavior.script_line_count.get() {
            let line = behavior.script_lines.borrow()[string_index as usize].clone();
            let line_type = behavior.script_line_types.borrow()[string_index as usize];
            if !self.write_ansi_text(&line) || !self.write_int32(line_type as i32) {
                return PacketResult::WriteFailed;
            }
        }
        if !self.write_int32(behavior.offer_kind.get() as i32)
            || !self.write_u_int32(behavior.user.get())
            || !self.write_int32(behavior.response_type.get() as i32)
            || !self.write_formatted_text(&behavior.offer_text)
            || !self.write_formatted_text(&behavior.offer_information)
            || !self.write_u_int32(behavior.rtc.get())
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
        let behavior = &self.behavior;
        let read_flag = |flag: &mut bool| -> bool {
            let mut value = 0u8;
            if !self.read_byte(&mut value) {
                return false;
            }
            *flag = value == 1;
            true
        };

        let mut character_count = 0u32;
        if !read_cell(&behavior.id, |value| self.read_u_int32(value))
            || !read_cell(&behavior.room, |value| self.read_id(value))
            || !read_cell(&behavior.place_entities, read_flag)
            || !read_cell(&behavior.autoplay, read_flag)
            || !read_cell(&behavior.skippable, read_flag)
            || !read_cell(&behavior.relocate_location, |value| self.read_id(value))
            || !read_cell(&behavior.start_room, |value| self.read_id(value))
            || !read_cell(&behavior.bind_character, read_flag)
            || !self.read_u_int32(&mut character_count)
        {
            return self.cursor().error.get();
        }
        if character_count as usize > behavior.characters.borrow().len() {
            return PacketResult::TooLong;
        }
        behavior.character_count.set(character_count as i32);
        for character_index in 0..behavior.character_count.get() as usize {
            let mut character = behavior.characters.borrow()[character_index];
            let mut fixture = behavior.fixtures.borrow()[character_index].clone();
            let result = self.read_u_int32(&mut character) && {
                let read = self.read_ansi_text(&mut fixture);
                behavior.fixtures.borrow_mut()[character_index] = fixture;
                read
            };
            behavior.characters.borrow_mut()[character_index] = character;
            if !result {
                return self.cursor().error.get();
            }
        }
        let mut string_count = 0u32;
        if !self.read_u_int32(&mut string_count) {
            return self.cursor().error.get();
        }
        if string_count as usize > behavior.script_lines.borrow().len() {
            return PacketResult::TooLong;
        }
        behavior.script_line_count.set(string_count as i32);
        for string_index in 0..behavior.script_line_count.get() as usize {
            let mut line = behavior.script_lines.borrow()[string_index].clone();
            let mut line_type = behavior.script_line_types.borrow()[string_index];
            let result = self.read_ansi_text(&mut line) && {
                let read = self.read_enum(&mut line_type);
                behavior.script_line_types.borrow_mut()[string_index] = line_type;
                read
            };
            behavior.script_lines.borrow_mut()[string_index] = line;
            if !result {
                return self.cursor().error.get();
            }
        }
        if !read_cell(&behavior.offer_kind, |value| self.read_enum(value))
            || !read_cell(&behavior.user, |value| self.read_u_int32(value))
            || !read_cell(&behavior.response_type, |value| self.read_enum(value))
            || !self.read_formatted_text(&behavior.offer_text)
            || !self.read_formatted_text(&behavior.offer_information)
            || !read_cell(&behavior.rtc, |value| self.read_u_int32(value))
        {
            return self.cursor().error.get();
        }
        if self.cursor().size.get() != end {
            return PacketResult::InvalidArgument;
        }
        self.end_read(read)
    }
}
