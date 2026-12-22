use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use crate::server::space::ShipRequest;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientRequestEventPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub request_type: Cell<ShipRequest>,
    pub ship: Cell<ObjectId>,
    pub target: Cell<ObjectId>,
    pub next_ring: Cell<ObjectId>,
    pub no_timeout: Cell<bool>,
}

impl ClientRequestEventPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            request_type: Cell::new(ShipRequest::Dock),
            ship: Cell::new(ObjectId::none()),
            target: Cell::new(ObjectId::none()),
            next_ring: Cell::new(ObjectId::none()),
            no_timeout: Cell::new(false),
        });
        packet.set_type(PacketType::RequestEvent);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientRequestEventPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_byte(self.request_type.get().0 as u8)
            || !self.write_id(&self.ship.get())
            || !self.write_id(&self.target.get())
            || !self.write_id(&self.next_ring.get())
            || !self.write_bool(self.no_timeout.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        let mut request_type = 0u8;
        self.begin_read(buffer, max_size);
        if !self.read_byte(&mut request_type)
            || !read_cell(&self.ship, |value| self.read_id(value))
            || !read_cell(&self.target, |value| self.read_id(value))
            || !read_cell(&self.next_ring, |value| self.read_id(value))
            || !read_cell(&self.no_timeout, |value| self.read_bool(value))
        {
            return self.cursor().error.get();
        }
        self.request_type.set(ShipRequest(request_type as u32));
        self.end_read(read)
    }
}
