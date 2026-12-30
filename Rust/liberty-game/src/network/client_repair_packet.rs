use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::server::RepairRequest;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientRepairPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub request: RefCell<RepairRequest>,
}

impl ClientRepairPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            request: RefCell::new(RepairRequest::default()),
        });
        packet.set_type(PacketType::Repair);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn write_ids(&self, ids: &[u16]) -> bool {
        self.write_u_int32(ids.len() as u32) && ids.iter().all(|id| self.write_u_int16(*id))
    }
    fn read_ids(&self, ids: &mut Vec<u16>) -> bool {
        let mut count = 0u32;
        if !self.read_u_int32(&mut count) {
            return false;
        }
        ids.clear();
        for _ in 0..count {
            let mut id = 0u16;
            if !self.read_u_int16(&mut id) {
                return false;
            }
            ids.push(id);
        }
        true
    }
}

impl Packet for ClientRepairPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let request = self.request.borrow();
        if !self.begin_write(max_size)
            || !self.write_bool(request.hull)
            || !self.write_ids(&request.groups)
            || !self.write_ids(&request.equipment)
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut request = RepairRequest::default();
        let result = self.read_bool(&mut request.hull)
            && self.read_ids(&mut request.groups)
            && self.read_ids(&mut request.equipment);
        *self.request.borrow_mut() = request;
        if !result {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
