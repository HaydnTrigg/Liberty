use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::ValuePairPacket;
use crate::network::ValuePairPacketBase;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerGameflowDestroyMissionComputerPacket {
    pub this: Weak<Self>,
    pub base: ValuePairPacketBase,
}

impl ServerGameflowDestroyMissionComputerPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ValuePairPacketBase::new(),
        });
        packet.set_type(PacketType::GameflowDestroyMissionComputer);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerGameflowDestroyMissionComputerPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        crate::network::value_pair_packet_serialize(self, buffer, max_size, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        crate::network::value_pair_packet_deserialize(self, buffer, max_size, read)
    }
}

impl ValuePairPacket for ServerGameflowDestroyMissionComputerPacket {
    fn value_pair_packet_base(&self) -> &ValuePairPacketBase {
        &self.base
    }
    fn value_pair_packet_rc(&self) -> Rc<dyn ValuePairPacket> {
        self.rc()
    }
}
