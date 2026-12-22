use crate::Text;
use crate::common::ClientId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::PlayerListAction;
use crate::network::read_cell;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerPlayerListPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub action: Cell<PlayerListAction>,
    pub name: RefCell<Option<String>>,
    pub player: Cell<ClientId>,
    pub quiet: Cell<bool>,
}

impl ServerPlayerListPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            action: Cell::new(PlayerListAction::None),
            name: RefCell::new(None),
            player: Cell::new(ClientId::default()),
            quiet: Cell::new(false),
        });
        packet.set_type(PacketType::PlayerList);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_name(&self, name: Option<&str>, player: ClientId) {
        self.player.set(player);
        *self.name.borrow_mut() =
            name.map(|name| Text::before_nul(&name.encode_utf16().collect::<Vec<u16>>()));
    }
}

impl Packet for ServerPlayerListPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let mut terminated: Vec<u16> = Vec::new();
        if let Some(name) = self.name.borrow().as_deref() {
            terminated.extend(name.encode_utf16());
            terminated.push(0);
        }
        let length = terminated.len() as u8;
        if !self.begin_write(max_size)
            || !self.write_u_int32(self.action.get().0)
            || !self.write_id(&self.player.get())
            || !self.write_bool(self.quiet.get())
            || !self.write_byte(length)
            || !self.write_chars(&terminated, length as u32)
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut length = 0u8;
        let mut action = 0u32;
        if !self.read_u_int32(&mut action)
            || !read_cell(&self.player, |value| self.read_id(value))
            || !read_cell(&self.quiet, |value| self.read_bool(value))
            || !self.read_byte(&mut length)
        {
            return self.cursor().error.get();
        }
        self.action.set(PlayerListAction(action));
        if length > 0 {
            let mut text = String::new();
            if !self.read_chars(&mut text, length as u32) {
                return self.cursor().error.get();
            }
            *self.name.borrow_mut() =
                Some(Text::before_nul(&text.encode_utf16().collect::<Vec<u16>>()));
        }
        self.end_read(read)
    }
}
