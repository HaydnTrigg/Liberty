use crate::common::ai::BehaviorType;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerSetManeuversPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub locked: Cell<bool>,
    pub disabled: RefCell<Vec<BehaviorType>>,
}

impl ServerSetManeuversPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            locked: Cell::new(false),
            disabled: RefCell::new(Vec::new()),
        });
        packet.set_type(PacketType::SetManeuvers);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerSetManeuversPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let disabled = self.disabled.borrow();
        if !self.begin_write(max_size)
            || !self.write_bool(self.locked.get())
            || !self.write_u_int32(disabled.len() as u32)
            || !disabled.iter().all(|maneuver| self.write_int32(maneuver.0))
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut count = 0u32;
        if !read_cell(&self.locked, |value| self.read_bool(value)) || !self.read_u_int32(&mut count)
        {
            return self.cursor().error.get();
        }
        let mut disabled = Vec::new();
        for _ in 0..count {
            let mut maneuver = 0i32;
            if !self.read_int32(&mut maneuver) {
                return self.cursor().error.get();
            }
            disabled.push(BehaviorType(maneuver));
        }
        *self.disabled.borrow_mut() = disabled;
        self.end_read(read)
    }
}
