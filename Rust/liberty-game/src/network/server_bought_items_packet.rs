use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerBoughtItemsPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub items: RefCell<Vec<u16>>,
}

impl ServerBoughtItemsPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            items: RefCell::new(Vec::new()),
        });
        packet.set_type(PacketType::BoughtItems);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerBoughtItemsPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let items = self.items.borrow();
        if !self.begin_write(max_size)
            || !self.write_u_int32(items.len() as u32)
            || !items.iter().all(|item| self.write_u_int16(*item))
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut count = 0u32;
        let mut items = Vec::new();
        let mut result = self.read_u_int32(&mut count);
        for _ in 0..count {
            let mut item = 0u16;
            result = result && self.read_u_int16(&mut item);
            if !result {
                break;
            }
            items.push(item);
        }
        *self.items.borrow_mut() = items;
        if !result {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
