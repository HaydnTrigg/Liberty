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

pub struct ServerRequestReturnedPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub ship: Cell<ObjectId>,
    pub request_type: Cell<ShipRequest>,
    pub response: Cell<i8>,
    pub port: Cell<i8>,
}

impl ServerRequestReturnedPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            ship: Cell::new(ObjectId::none()),
            request_type: Cell::new(ShipRequest::Dock),
            response: Cell::new(0),
            port: Cell::new(0),
        });
        packet.set_type(PacketType::RequestReturned);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerRequestReturnedPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.ship.get())
            || !self.write_byte(self.request_type.get().0 as u8)
            || !self.write_s_byte(self.response.get())
            || !self.write_s_byte(self.port.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut request_type = 0u8;
        if !read_cell(&self.ship, |value| self.read_id(value))
            || !self.read_byte(&mut request_type)
            || !read_cell(&self.response, |value| self.read_s_byte(value))
            || !read_cell(&self.port, |value| self.read_s_byte(value))
        {
            return self.cursor().error.get();
        }
        self.request_type.set(ShipRequest(request_type as u32));
        self.end_read(read)
    }
}
