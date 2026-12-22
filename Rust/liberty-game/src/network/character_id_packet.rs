use crate::common::CharacterId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use std::cell::RefCell;
use std::rc::Rc;

pub struct CharacterIdPacketBase {
    pub base: PacketBase,
    pub id: RefCell<CharacterId>,
}

impl CharacterIdPacketBase {
    pub fn new() -> Self {
        Self {
            base: PacketBase::new(),
            id: RefCell::new(CharacterId::default()),
        }
    }
}

impl Default for CharacterIdPacketBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait CharacterIdPacket: Packet {
    fn character_id_packet_base(&self) -> &CharacterIdPacketBase;
    fn character_id_packet_rc(&self) -> Rc<dyn CharacterIdPacket>;
}

pub fn character_id_packet_serialize<This: CharacterIdPacket + ?Sized>(
    this: &This,
    buffer: &mut [u8],
    max_size: u32,
    written: &mut u32,
) -> PacketResult {
    let file_name = this.character_id_packet_base().id.borrow().get_bytes();
    let length = file_name.len() as u16;
    if !this.begin_write(max_size)
        || !this.write_u_int16(length)
        || !this.write_bytes(&file_name, length as u32)
    {
        return PacketResult::WriteFailed;
    }
    this.end_write(buffer, written)
}

pub fn character_id_packet_deserialize<This: CharacterIdPacket + ?Sized>(
    this: &This,
    buffer: &[u8],
    max_size: u32,
    read: &mut u32,
) -> PacketResult {
    this.begin_read(buffer, max_size);
    let mut length = 0u16;
    if !this.read_u_int16(&mut length) {
        return this.cursor().error.get();
    }
    if length as i32 > CharacterId::MAX_FILE_NAME_LENGTH {
        return PacketResult::TooLong;
    }
    let mut file_name = vec![0u8; length as usize];
    if !this.read_bytes(&mut file_name, length as u32) {
        return this.cursor().error.get();
    }
    *this.character_id_packet_base().id.borrow_mut() = CharacterId::from_bytes(&file_name);
    this.end_read(read)
}
