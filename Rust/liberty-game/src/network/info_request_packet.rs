use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;

pub struct InfoRequestPacketBase {
    pub base: PacketBase,
    pub id: Cell<u32>,
    pub enter: Cell<bool>,
}

impl InfoRequestPacketBase {
    pub fn new() -> Self {
        Self {
            base: PacketBase::new(),
            id: Cell::new(0),
            enter: Cell::new(false),
        }
    }
}

impl Default for InfoRequestPacketBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait InfoRequestPacket: Packet {
    fn info_request_packet_base(&self) -> &InfoRequestPacketBase;
    fn info_request_packet_rc(&self) -> Rc<dyn InfoRequestPacket>;
}

pub fn info_request_packet_serialize<This: InfoRequestPacket + ?Sized>(
    this: &This,
    buffer: &mut [u8],
    max_size: u32,
    written: &mut u32,
) -> PacketResult {
    let base = this.info_request_packet_base();
    if !this.begin_write(max_size)
        || !this.write_u_int32(base.id.get())
        || !this.write_bool(base.enter.get())
    {
        return PacketResult::WriteFailed;
    }
    this.end_write(buffer, written)
}

pub fn info_request_packet_deserialize<This: InfoRequestPacket + ?Sized>(
    this: &This,
    buffer: &[u8],
    max_size: u32,
    read: &mut u32,
) -> PacketResult {
    let base = this.info_request_packet_base();
    this.begin_read(buffer, max_size);
    if !read_cell(&base.id, |value| this.read_u_int32(value))
        || !read_cell(&base.enter, |value| this.read_bool(value))
    {
        return this.cursor().error.get();
    }
    this.end_read(read)
}
