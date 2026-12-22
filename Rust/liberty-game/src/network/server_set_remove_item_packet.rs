use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::ValueTripletPacket;
use crate::network::ValueTripletPacketBase;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerSetRemoveItemPacket {
    pub this: Weak<Self>,
    pub base: ValueTripletPacketBase,
}

impl ServerSetRemoveItemPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ValueTripletPacketBase::new(),
        });
        packet.set_type(PacketType::SetRemoveItem);
        packet.base.second.set(0xFFFFFFFF);
        packet.base.third.set(0xFFFFFFFF);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerSetRemoveItemPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        crate::network::value_triplet_packet_serialize(self, buffer, max_size, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        crate::network::value_triplet_packet_deserialize(self, buffer, max_size, read)
    }
}

impl ValueTripletPacket for ServerSetRemoveItemPacket {
    fn value_triplet_packet_base(&self) -> &ValueTripletPacketBase {
        &self.base
    }
    fn value_triplet_packet_rc(&self) -> Rc<dyn ValueTripletPacket> {
        self.rc()
    }
}
