use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;

pub struct ValuePairPacketBase {
    pub base: PacketBase,
    pub first: Cell<u32>,
    pub second: Cell<u32>,
}

impl ValuePairPacketBase {
    pub fn new() -> Self {
        Self {
            base: PacketBase::new(),
            first: Cell::new(0),
            second: Cell::new(0),
        }
    }
}

impl Default for ValuePairPacketBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait ValuePairPacket: Packet {
    fn value_pair_packet_base(&self) -> &ValuePairPacketBase;
    fn value_pair_packet_rc(&self) -> Rc<dyn ValuePairPacket>;
}

pub fn value_pair_packet_serialize<This: ValuePairPacket + ?Sized>(
    this: &This,
    buffer: &mut [u8],
    max_size: u32,
    written: &mut u32,
) -> PacketResult {
    let base = this.value_pair_packet_base();
    if !this.begin_write(max_size)
        || !this.write_u_int32(base.first.get())
        || !this.write_u_int32(base.second.get())
    {
        return PacketResult::WriteFailed;
    }
    this.end_write(buffer, written)
}

pub fn value_pair_packet_deserialize<This: ValuePairPacket + ?Sized>(
    this: &This,
    buffer: &[u8],
    max_size: u32,
    read: &mut u32,
) -> PacketResult {
    let base = this.value_pair_packet_base();
    this.begin_read(buffer, max_size);
    if !read_cell(&base.first, |value| this.read_u_int32(value))
        || !read_cell(&base.second, |value| this.read_u_int32(value))
    {
        return this.cursor().error.get();
    }
    this.end_read(read)
}
