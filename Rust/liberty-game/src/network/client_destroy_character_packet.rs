use crate::network::CharacterIdPacket;
use crate::network::CharacterIdPacketBase;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientDestroyCharacterPacket {
    pub this: Weak<Self>,
    pub base: CharacterIdPacketBase,
}

impl ClientDestroyCharacterPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: CharacterIdPacketBase::new(),
        });
        packet.set_type(PacketType::DestroyCharacter);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientDestroyCharacterPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        crate::network::character_id_packet_serialize(self, buffer, max_size, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        crate::network::character_id_packet_deserialize(self, buffer, max_size, read)
    }
}

impl CharacterIdPacket for ClientDestroyCharacterPacket {
    fn character_id_packet_base(&self) -> &CharacterIdPacketBase {
        &self.base
    }
    fn character_id_packet_rc(&self) -> Rc<dyn CharacterIdPacket> {
        self.rc()
    }
}
