use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerClockPongPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub sent: Cell<f64>,
    pub time: Cell<f64>,
}

impl ServerClockPongPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            sent: Cell::new(0.0),
            time: Cell::new(0.0),
        });
        packet.set_type(PacketType::ClockPong);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerClockPongPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_double(self.sent.get())
            || !self.write_double(self.time.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.sent, |value| self.read_double(value))
            || !read_cell(&self.time, |value| self.read_double(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
