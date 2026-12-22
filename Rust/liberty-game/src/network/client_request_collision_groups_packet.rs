use crate::network::CollisionGroupListPacket;
use crate::network::CollisionGroupListPacketBase;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientRequestCollisionGroupsPacket {
    pub this: Weak<Self>,
    pub base: CollisionGroupListPacketBase,
}

impl ClientRequestCollisionGroupsPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: CollisionGroupListPacketBase::new(),
        });
        packet.set_type(PacketType::RequestCollisionGroups);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientRequestCollisionGroupsPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        crate::network::collision_group_list_packet_serialize(self, buffer, max_size, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        crate::network::collision_group_list_packet_deserialize(self, buffer, max_size, read)
    }
}

impl CollisionGroupListPacket for ClientRequestCollisionGroupsPacket {
    fn collision_group_list_packet_base(&self) -> &CollisionGroupListPacketBase {
        &self.base
    }
    fn collision_group_list_packet_rc(&self) -> Rc<dyn CollisionGroupListPacket> {
        self.rc()
    }
}
