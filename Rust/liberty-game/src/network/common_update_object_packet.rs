use crate::common::ai::BehaviorType;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::UpdateObjectData;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonUpdateObjectPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub data: Cell<UpdateObjectData>,
}

impl CommonUpdateObjectPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            data: Cell::new(UpdateObjectData::new()),
        });
        packet.set_type(PacketType::UpdateObject);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonUpdateObjectPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let data = self.data.get();
        if !self.begin_write(max_size)
            || !self.write_s_byte(data.state.0 as i8)
            || !self.write_id(&data.object_id)
            || !self.write_vector(data.motion.position)
            || !self.write_orientation(data.motion.orientation)
            || !self.write_half_vector(data.motion.velocity)
            || !self.write_half_vector(data.motion.angular_velocity)
            || !self.write_s_byte(PacketBase::pack_unit(data.throttle))
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut data = self.data.get();
        let mut state = 0i8;
        let mut throttle = 0i8;
        let result = self.read_s_byte(&mut state)
            && self.read_id(&mut data.object_id)
            && self.read_vector(&mut data.motion.position)
            && self.read_orientation(&mut data.motion.orientation)
            && self.read_half_vector(&mut data.motion.velocity)
            && self.read_half_vector(&mut data.motion.angular_velocity)
            && self.read_s_byte(&mut throttle);
        if !result {
            self.data.set(data);
            return self.cursor().error.get();
        }
        data.throttle = PacketBase::unpack_unit(throttle);
        data.state = BehaviorType(state as i32);
        self.data.set(data);
        self.end_read(read)
    }
}
