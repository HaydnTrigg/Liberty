use crate::common::ClientId;
use std::cell::Cell;
use std::hash::Hash;
use std::hash::Hasher;

thread_local! {
    static CHAT_ID_CONSOLE: Cell<ChatId> = const { Cell::new(ChatId { number: 0, is_channel: false }) };
    static CHAT_ID_UNIVERSE: Cell<ChatId> = const { Cell::new(ChatId { number: 0, is_channel: true }) };
    static CHAT_ID_SYSTEM: Cell<ChatId> = const { Cell::new(ChatId { number: 1, is_channel: true }) };
    static CHAT_ID_LOCAL: Cell<ChatId> = const { Cell::new(ChatId { number: 2, is_channel: true }) };
    static CHAT_ID_GROUP: Cell<ChatId> = const { Cell::new(ChatId { number: 3, is_channel: true }) };
    static CHAT_ID_GROUP_CONTROL: Cell<ChatId> = const { Cell::new(ChatId { number: 4, is_channel: true }) };
}

#[derive(Clone, Copy, Default)]
pub struct ChatId {
    number: u16,
    pub is_channel: bool,
}

impl ChatId {
    pub const CHANNEL_SHIFT: i32 = 16;
    pub fn console() -> ChatId {
        CHAT_ID_CONSOLE.with(Cell::get)
    }
    pub fn set_console(value: ChatId) {
        CHAT_ID_CONSOLE.with(|cell| cell.set(value));
    }
    pub fn universe() -> ChatId {
        CHAT_ID_UNIVERSE.with(Cell::get)
    }
    pub fn set_universe(value: ChatId) {
        CHAT_ID_UNIVERSE.with(|cell| cell.set(value));
    }
    pub fn system() -> ChatId {
        CHAT_ID_SYSTEM.with(Cell::get)
    }
    pub fn set_system(value: ChatId) {
        CHAT_ID_SYSTEM.with(|cell| cell.set(value));
    }
    pub fn local() -> ChatId {
        CHAT_ID_LOCAL.with(Cell::get)
    }
    pub fn set_local(value: ChatId) {
        CHAT_ID_LOCAL.with(|cell| cell.set(value));
    }
    pub fn group() -> ChatId {
        CHAT_ID_GROUP.with(Cell::get)
    }
    pub fn set_group(value: ChatId) {
        CHAT_ID_GROUP.with(|cell| cell.set(value));
    }
    pub fn group_control() -> ChatId {
        CHAT_ID_GROUP_CONTROL.with(Cell::get)
    }
    pub fn set_group_control(value: ChatId) {
        CHAT_ID_GROUP_CONTROL.with(|cell| cell.set(value));
    }
    pub fn new() -> Self {
        Self {
            number: 0,
            is_channel: false,
        }
    }
    pub fn new_client(client: ClientId) -> Self {
        Self {
            number: client.value as u16,
            is_channel: false,
        }
    }
    pub fn new_number_is_channel(number: u16, is_channel: bool) -> Self {
        Self { number, is_channel }
    }
    pub fn value(&self) -> u32 {
        self.number as u32 | ((if self.is_channel { 1u32 } else { 0 }) << Self::CHANNEL_SHIFT)
    }
    pub fn client(&self) -> ClientId {
        if self.is_channel {
            ClientId::none()
        } else {
            ClientId::new(self.number as u32)
        }
    }
}

impl PartialEq for ChatId {
    fn eq(&self, other: &Self) -> bool {
        self.value() == other.value()
    }
}

impl Eq for ChatId {}

impl Hash for ChatId {
    fn hash<H: Hasher>(&self, state: &mut H) {
        (self.value() as i32).hash(state);
    }
}

impl From<ClientId> for ChatId {
    fn from(value: ClientId) -> ChatId {
        ChatId::new_client(value)
    }
}
