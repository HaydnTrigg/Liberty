use crate::network::FloatPacket;
use crate::network::FloatPacketBase;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientRequestDifficultyScalePacket {
    pub this: Weak<Self>,
    pub base: FloatPacketBase,
}

impl ClientRequestDifficultyScalePacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: FloatPacketBase::new(),
        });
        packet.set_type(PacketType::RequestDifficultyScale);
        packet.float_packet_base().value.set(1.0);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientRequestDifficultyScalePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        crate::network::float_packet_serialize(self, buffer, max_size, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        crate::network::float_packet_deserialize(self, buffer, max_size, read)
    }
}

impl FloatPacket for ClientRequestDifficultyScalePacket {
    fn float_packet_base(&self) -> &FloatPacketBase {
        &self.base
    }
    fn float_packet_rc(&self) -> Rc<dyn FloatPacket> {
        self.rc()
    }
}
