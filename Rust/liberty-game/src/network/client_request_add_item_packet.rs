use crate::common::ArchetypeId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientRequestAddItemPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub archetype_id: Cell<ArchetypeId>,
    pub count: Cell<i32>,
    pub status: Cell<f32>,
    pub mounted: Cell<bool>,
    pub hardpoint: RefCell<Option<String>>,
}

impl ClientRequestAddItemPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            archetype_id: Cell::new(ArchetypeId::none()),
            count: Cell::new(0),
            status: Cell::new(0.0),
            mounted: Cell::new(false),
            hardpoint: RefCell::new(None),
        });
        packet.set_type(PacketType::RequestAddItem);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_hardpoint(&self, hardpoint: &str) {
        *self.hardpoint.borrow_mut() = Some(PacketBase::ansi_text(hardpoint));
    }
}

impl Packet for ClientRequestAddItemPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let terminated = PacketBase::terminated_ansi(self.hardpoint.borrow().as_deref());
        if !self.begin_write(max_size)
            || !self.write_id(&self.archetype_id.get())
            || !self.write_int32(self.count.get())
            || !self.write_single(self.status.get())
            || !self.write_bool(self.mounted.get())
            || !self.write_u_int32(terminated.len() as u32)
            || !self.write_bytes(&terminated, terminated.len() as u32)
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut hardpoint_length = 0u32;
        let mut hardpoint = self.hardpoint.borrow().clone();
        let result = read_cell(&self.archetype_id, |value| self.read_id(value))
            && read_cell(&self.count, |value| self.read_int32(value))
            && read_cell(&self.status, |value| self.read_single(value))
            && read_cell(&self.mounted, |value| self.read_bool(value))
            && self.read_u_int32(&mut hardpoint_length)
            && self.read_terminated_ansi(&mut hardpoint, hardpoint_length);
        *self.hardpoint.borrow_mut() = hardpoint;
        if !result {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
