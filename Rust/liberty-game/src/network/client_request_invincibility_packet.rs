use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use crate::server::InvincibilityReason;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientRequestInvincibilityPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub ship: Cell<ObjectId>,
    pub reason: Cell<InvincibilityReason>,
    pub enable: Cell<bool>,
}

impl ClientRequestInvincibilityPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            ship: Cell::new(ObjectId::none()),
            reason: Cell::new(InvincibilityReason::None),
            enable: Cell::new(false),
        });
        packet.set_type(PacketType::RequestInvincibility);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientRequestInvincibilityPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.ship.get())
            || !self.write_byte(self.reason.get().0 as u8)
            || !self.write_bool(self.enable.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        let mut reason = 0u8;
        self.begin_read(buffer, max_size);
        if !read_cell(&self.ship, |value| self.read_id(value))
            || !self.read_byte(&mut reason)
            || !read_cell(&self.enable, |value| self.read_bool(value))
        {
            return self.cursor().error.get();
        }
        self.reason.set(InvincibilityReason(reason as i32));
        self.end_read(read)
    }
}
