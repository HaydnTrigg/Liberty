use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonRequestRankLevelPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub level: Cell<i32>,
}

impl CommonRequestRankLevelPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            level: Cell::new(0),
        });
        packet.set_type(PacketType::RequestRankLevel);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonRequestRankLevelPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_u_int32(4)
            || !self.write_int32(self.level.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut size = 0u32;
        if !self.read_u_int32(&mut size) {
            return self.cursor().error.get();
        }
        if size != 4 {
            return PacketResult::InvalidArgument;
        }
        if !read_cell(&self.level, |value| self.read_int32(value)) {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
