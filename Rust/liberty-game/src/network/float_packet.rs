use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;

pub struct FloatPacketBase {
    pub base: PacketBase,
    pub value: Cell<f32>,
}

impl FloatPacketBase {
    pub fn new() -> Self {
        Self {
            base: PacketBase::new(),
            value: Cell::new(0.0),
        }
    }
}

impl Default for FloatPacketBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait FloatPacket: Packet {
    fn float_packet_base(&self) -> &FloatPacketBase;
    fn float_packet_rc(&self) -> Rc<dyn FloatPacket>;
}

pub fn float_packet_serialize<This: FloatPacket + ?Sized>(
    this: &This,
    buffer: &mut [u8],
    max_size: u32,
    written: &mut u32,
) -> PacketResult {
    if !this.begin_write(max_size) || !this.write_single(this.float_packet_base().value.get()) {
        return PacketResult::WriteFailed;
    }
    this.end_write(buffer, written)
}

pub fn float_packet_deserialize<This: FloatPacket + ?Sized>(
    this: &This,
    buffer: &[u8],
    max_size: u32,
    read: &mut u32,
) -> PacketResult {
    this.begin_read(buffer, max_size);
    if !read_cell(&this.float_packet_base().value, |value| {
        this.read_single(value)
    }) {
        return this.cursor().error.get();
    }
    this.end_read(read)
}
