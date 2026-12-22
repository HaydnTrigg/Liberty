use crate::Text;
use crate::common::CharacterId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientSaveGamePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub id: RefCell<CharacterId>,
    pub description: RefCell<Option<String>>,
}

impl ClientSaveGamePacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            id: RefCell::new(CharacterId::default()),
            description: RefCell::new(None),
        });
        packet.set_type(PacketType::SaveGame);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_description(&self, text: Option<&str>) {
        if let Some(text) = text {
            let units: Vec<u16> = text.encode_utf16().collect();
            *self.description.borrow_mut() = Some(Text::before_nul(&units));
        }
    }
}

impl Packet for ClientSaveGamePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let terminated: Vec<u16> = match self.description.borrow().as_deref() {
            Some(description) => description
                .encode_utf16()
                .chain(std::iter::once(0))
                .collect(),
            None => Vec::new(),
        };
        let length = terminated.len() as u32;
        if !self.begin_write(max_size)
            || !self.write_u_int32(length)
            || !self.write_chars(&terminated, length)
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut length = 0u32;
        if !self.read_u_int32(&mut length) {
            return self.cursor().error.get();
        }
        if length > 0 {
            let mut text = String::new();
            if !self.read_chars(&mut text, length) {
                return self.cursor().error.get();
            }
            let units: Vec<u16> = text.encode_utf16().collect();
            *self.description.borrow_mut() = Some(Text::before_nul(&units));
        }
        self.end_read(read)
    }
}
