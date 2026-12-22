use crate::common::OfferResponseType;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientMissionResponsePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub id: Cell<u32>,
    pub kind: Cell<OfferResponseType>,
    pub accepted: Cell<bool>,
}

impl ClientMissionResponsePacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            id: Cell::new(0),
            kind: Cell::new(OfferResponseType::None),
            accepted: Cell::new(false),
        });
        packet.set_type(PacketType::MissionResponse);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientMissionResponsePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_u_int32(self.id.get())
            || !self.write_u_int32(self.kind.get() as u32)
            || !self.write_bool(self.accepted.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.id, |value| self.read_u_int32(value))
            || !read_cell(&self.kind, |value| self.read_enum(value))
            || !read_cell(&self.accepted, |value| self.read_bool(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
