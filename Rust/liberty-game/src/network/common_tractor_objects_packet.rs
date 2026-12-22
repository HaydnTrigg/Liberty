use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonTractorObjectsPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub ship: Cell<ObjectId>,
    pub tractor: Cell<u16>,
    pub objects: RefCell<Vec<ObjectId>>,
}

impl CommonTractorObjectsPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            ship: Cell::new(ObjectId::none()),
            tractor: Cell::new(0),
            objects: RefCell::new(Vec::new()),
        });
        packet.set_type(PacketType::TractorObjects);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonTractorObjectsPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let objects = self.objects.borrow().clone();
        if !self.begin_write(max_size)
            || !self.write_id(&self.ship.get())
            || !self.write_u_int16(self.tractor.get())
            || !self.write_u_int16(objects.len() as u16)
        {
            return PacketResult::WriteFailed;
        }
        for object in &objects {
            if !self.write_id(object) {
                return PacketResult::WriteFailed;
            }
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut count = 0u16;
        if !read_cell(&self.ship, |value| self.read_id(value))
            || !read_cell(&self.tractor, |value| self.read_u_int16(value))
            || !self.read_u_int16(&mut count)
        {
            return self.cursor().error.get();
        }
        for _ in 0..count {
            let mut object = ObjectId::none();
            if !self.read_id(&mut object) {
                return self.cursor().error.get();
            }
            self.objects.borrow_mut().push(object);
        }
        self.end_read(read)
    }
}
