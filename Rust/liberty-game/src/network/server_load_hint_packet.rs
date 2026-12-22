use crate::common::Costume;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerLoadHintPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub costume: RefCell<Costume>,
}

impl ServerLoadHintPacket {
    const COSTUME_KIND: u32 = 1;
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            costume: RefCell::new(Costume::default()),
        });
        packet.set_type(PacketType::LoadHint);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerLoadHintPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let costume = self.costume.borrow().clone();
        if !self.begin_write(max_size)
            || !self.write_u_int32(Self::COSTUME_KIND)
            || !self.write_u_int32(costume.head)
            || !self.write_u_int32(costume.body)
            || !self.write_u_int32(costume.left_hand)
            || !self.write_u_int32(costume.right_hand)
            || !self.write_int32(costume.accessory_count())
            || !self.write_u_int32s(&costume.accessories(), costume.accessory_count() as u32)
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut kind = 0u32;
        let mut accessory_count = 0u32;
        let mut costume = self.costume.borrow().clone();
        let fields_read = self.read_u_int32(&mut kind)
            && self.read_u_int32(&mut costume.head)
            && self.read_u_int32(&mut costume.body)
            && self.read_u_int32(&mut costume.left_hand)
            && self.read_u_int32(&mut costume.right_hand)
            && self.read_u_int32(&mut accessory_count);
        *self.costume.borrow_mut() = costume;
        if !fields_read {
            return self.cursor().error.get();
        }
        if kind != Self::COSTUME_KIND {
            return PacketResult::InvalidArgument;
        }
        if accessory_count > Costume::MAX_ACCESSORIES as u32 {
            return PacketResult::TooLong;
        }
        let mut accessory_ids = vec![0u32; accessory_count as usize];
        let accessories_read = self.read_u_int32s(&mut accessory_ids, accessory_count);
        self.costume.borrow_mut().set_accessories(&accessory_ids);
        if !accessories_read {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
