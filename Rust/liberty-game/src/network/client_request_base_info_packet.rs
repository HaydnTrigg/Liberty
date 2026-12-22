use crate::network::InfoRequestPacket;
use crate::network::InfoRequestPacketBase;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientRequestBaseInfoPacket {
    pub this: Weak<Self>,
    pub base: InfoRequestPacketBase,
}

impl ClientRequestBaseInfoPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: InfoRequestPacketBase::new(),
        });
        packet.set_type(PacketType::RequestBaseInfo);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientRequestBaseInfoPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        crate::network::info_request_packet_serialize(self, buffer, max_size, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        crate::network::info_request_packet_deserialize(self, buffer, max_size, read)
    }
}

impl InfoRequestPacket for ClientRequestBaseInfoPacket {
    fn info_request_packet_base(&self) -> &InfoRequestPacketBase {
        &self.base
    }
    fn info_request_packet_rc(&self) -> Rc<dyn InfoRequestPacket> {
        self.rc()
    }
}
