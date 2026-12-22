use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use crate::server::CommResult;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientCommCompletePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub sender: Cell<ObjectId>,
    pub receiver: Cell<ObjectId>,
    pub line: Cell<u32>,
    pub result: Cell<CommResult>,
}

impl ClientCommCompletePacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            sender: Cell::new(ObjectId::none()),
            receiver: Cell::new(ObjectId::none()),
            line: Cell::new(0),
            result: Cell::new(CommResult::Said),
        });
        packet.set_type(PacketType::CommComplete);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientCommCompletePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.sender.get())
            || !self.write_id(&self.receiver.get())
            || !self.write_u_int32(self.line.get())
            || !self.write_u_int32(self.result.get().0 as u32)
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        let mut result = 0u32;
        self.begin_read(buffer, max_size);
        if !read_cell(&self.sender, |value| self.read_id(value))
            || !read_cell(&self.receiver, |value| self.read_id(value))
            || !read_cell(&self.line, |value| self.read_u_int32(value))
            || !self.read_u_int32(&mut result)
        {
            return self.cursor().error.get();
        }
        self.result.set(CommResult(result as i32));
        self.end_read(read)
    }
}
