use crate::network::EquipmentListPacket;
use crate::network::EquipmentListPacketBase;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientRequestEquipmentPacket {
    pub this: Weak<Self>,
    pub base: EquipmentListPacketBase,
}

impl ClientRequestEquipmentPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EquipmentListPacketBase::new(),
        });
        packet.set_type(PacketType::RequestEquipment);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientRequestEquipmentPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        crate::network::equipment_list_packet_serialize(self, buffer, max_size, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        crate::network::equipment_list_packet_deserialize(self, buffer, max_size, read)
    }
}

impl EquipmentListPacket for ClientRequestEquipmentPacket {
    fn equipment_list_packet_base(&self) -> &EquipmentListPacketBase {
        &self.base
    }
    fn equipment_list_packet_rc(&self) -> Rc<dyn EquipmentListPacket> {
        self.rc()
    }
}
