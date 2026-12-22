use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use crate::server::ChatId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonChatMessagePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub to: Cell<ChatId>,
    pub from: Cell<ChatId>,
    pub message_size: Cell<u32>,
    pub message: RefCell<Option<Vec<u8>>>,
}

impl CommonChatMessagePacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            to: Cell::new(ChatId::default()),
            from: Cell::new(ChatId::default()),
            message_size: Cell::new(0),
            message: RefCell::new(None),
        });
        packet.set_type(PacketType::ChatMessage);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_message(&self, bytes: Option<&[u8]>, size: u32) {
        match bytes {
            Some(bytes) if size != 0 => {
                self.message_size.set(size);
                *self.message.borrow_mut() = Some(bytes[..size as usize].to_vec());
            }
            _ => {
                self.message_size.set(0);
                *self.message.borrow_mut() = None;
            }
        }
    }
    pub fn chat_id_from_value(value: u32) -> ChatId {
        ChatId::new_number_is_channel(value as u16, ((value >> ChatId::CHANNEL_SHIFT) & 0xFF) != 0)
    }
}

impl Packet for CommonChatMessagePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let message = self.message.borrow().clone();
        if !self.begin_write(max_size)
            || !self.write_u_int32(self.message_size.get())
            || !self.write_bytes(message.as_deref().unwrap_or(&[]), self.message_size.get())
            || !self.write_u_int32(self.to.get().value())
            || !self.write_u_int32(self.from.get().value())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        *self.message.borrow_mut() = None;
        let mut to_value = 0u32;
        let mut from_value = 0u32;
        let mut message = None;
        let result = read_cell(&self.message_size, |value| self.read_u_int32(value))
            && {
                let read = self.read_byte_array(&mut message, self.message_size.get());
                *self.message.borrow_mut() = message;
                read
            }
            && self.read_u_int32(&mut to_value)
            && self.read_u_int32(&mut from_value);
        if !result {
            return self.cursor().error.get();
        }
        self.to.set(Self::chat_id_from_value(to_value));
        self.from.set(Self::chat_id_from_value(from_value));
        self.end_read(read)
    }
}
