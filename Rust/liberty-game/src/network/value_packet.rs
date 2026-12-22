use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;

pub struct ValuePacketBase {
    pub base: PacketBase,
    pub value: Cell<u32>,
}

impl ValuePacketBase {
    pub fn new() -> Self {
        Self {
            base: PacketBase::new(),
            value: Cell::new(0),
        }
    }
}

impl Default for ValuePacketBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait ValuePacket: Packet {
    fn value_packet_base(&self) -> &ValuePacketBase;
    fn value_packet_rc(&self) -> Rc<dyn ValuePacket>;
}

pub fn value_packet_serialize<This: ValuePacket + ?Sized>(
    this: &This,
    buffer: &mut [u8],
    max_size: u32,
    written: &mut u32,
) -> PacketResult {
    if !this.begin_write(max_size) || !this.write_u_int32(this.value_packet_base().value.get()) {
        return PacketResult::WriteFailed;
    }
    this.end_write(buffer, written)
}

pub fn value_packet_deserialize<This: ValuePacket + ?Sized>(
    this: &This,
    buffer: &[u8],
    max_size: u32,
    read: &mut u32,
) -> PacketResult {
    this.begin_read(buffer, max_size);
    if !read_cell(&this.value_packet_base().value, |value| {
        this.read_u_int32(value)
    }) {
        return this.cursor().error.get();
    }
    this.end_read(read)
}
