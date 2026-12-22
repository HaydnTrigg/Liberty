use crate::common::VisitState;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::server::VisitEntry;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonSetVisitedStatePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub visits: RefCell<Vec<VisitEntry>>,
}

impl CommonSetVisitedStatePacket {
    pub const VISIT_ENTRY_SIZE: u32 = 5;
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            visits: RefCell::new(Vec::new()),
        });
        packet.set_type(PacketType::SetVisitedState);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonSetVisitedStatePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let visits = self.visits.borrow().clone();
        let count = visits.len() as u32;
        if !self.begin_write(max_size)
            || !self.write_u_int32(4u32.wrapping_add(count.wrapping_mul(Self::VISIT_ENTRY_SIZE)))
            || !self.write_int32(count as i32)
        {
            return PacketResult::WriteFailed;
        }
        for visit in &visits {
            if !self.write_u_int32(visit.id) || !self.write_byte(visit.visit.0) {
                return PacketResult::WriteFailed;
            }
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut size = 0u32;
        let mut count = 0i32;
        if !self.read_u_int32(&mut size) || !self.read_int32(&mut count) {
            return self.cursor().error.get();
        }
        if count < 0 || size as u64 != 4 + count as u64 * Self::VISIT_ENTRY_SIZE as u64 {
            return PacketResult::InvalidArgument;
        }
        if !self.can_read(count as u64 * Self::VISIT_ENTRY_SIZE as u64) {
            return self.cursor().error.get();
        }

        for _ in 0..count {
            let mut visit = VisitEntry::default();
            let mut state = 0u8;
            if !self.read_u_int32(&mut visit.id) || !self.read_byte(&mut state) {
                return self.cursor().error.get();
            }
            visit.visit = VisitState(state);
            self.visits.borrow_mut().push(visit);
        }
        self.end_read(read)
    }
}
