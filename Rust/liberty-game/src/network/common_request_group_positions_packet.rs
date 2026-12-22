use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::server::GroupPosition;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonRequestGroupPositionsPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub positions: RefCell<Vec<GroupPosition>>,
}

impl CommonRequestGroupPositionsPacket {
    pub const POSITION_SIZE: u32 = 24;
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            positions: RefCell::new(Vec::new()),
        });
        packet.set_type(PacketType::RequestGroupPositions);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonRequestGroupPositionsPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let positions = self.positions.borrow().clone();
        let count = positions.len() as u32;
        if !self.begin_write(max_size)
            || !self.write_u_int32(4u32.wrapping_add(count.wrapping_mul(Self::POSITION_SIZE)))
            || !self.write_int32(count as i32)
        {
            return PacketResult::WriteFailed;
        }
        for position in &positions {
            if !self.write_single(position.position.x)
                || !self.write_single(position.position.y)
                || !self.write_single(position.position.z)
                || !self.write_id(&position.base_2)
                || !self.write_id(&position.system)
                || !self.write_int32(position.reputation)
            {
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
        if count < 0 || size as u64 != 4 + count as u64 * Self::POSITION_SIZE as u64 {
            return PacketResult::InvalidArgument;
        }
        if !self.can_read(count as u64 * Self::POSITION_SIZE as u64) {
            return self.cursor().error.get();
        }

        for _ in 0..count {
            let mut position = GroupPosition::default();
            if !self.read_single(&mut position.position.x)
                || !self.read_single(&mut position.position.y)
                || !self.read_single(&mut position.position.z)
                || !self.read_id(&mut position.base_2)
                || !self.read_id(&mut position.system)
                || !self.read_int32(&mut position.reputation)
            {
                return self.cursor().error.get();
            }
            self.positions.borrow_mut().push(position);
        }
        self.end_read(read)
    }
}
