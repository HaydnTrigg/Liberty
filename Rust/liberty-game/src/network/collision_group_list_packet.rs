use crate::common::CollisionGroupState;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use std::cell::RefCell;
use std::rc::Rc;

pub struct CollisionGroupListPacketBase {
    pub base: PacketBase,
    pub groups: RefCell<Vec<CollisionGroupState>>,
}

impl CollisionGroupListPacketBase {
    pub fn new() -> Self {
        Self {
            base: PacketBase::new(),
            groups: RefCell::new(Vec::new()),
        }
    }
}

impl Default for CollisionGroupListPacketBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait CollisionGroupListPacket: Packet {
    fn collision_group_list_packet_base(&self) -> &CollisionGroupListPacketBase;
    fn collision_group_list_packet_rc(&self) -> Rc<dyn CollisionGroupListPacket>;
}

pub fn collision_group_list_packet_serialize<This: CollisionGroupListPacket + ?Sized>(
    this: &This,
    buffer: &mut [u8],
    max_size: u32,
    written: &mut u32,
) -> PacketResult {
    let groups = this
        .collision_group_list_packet_base()
        .groups
        .borrow()
        .clone();
    if !this.begin_write(max_size) || !this.write_u_int16(groups.len() as u16) {
        return PacketResult::WriteFailed;
    }
    for group in &groups {
        if !this.write_u_int16(group.id) || !this.write_single(group.health) {
            return PacketResult::WriteFailed;
        }
    }
    this.end_write(buffer, written)
}

pub fn collision_group_list_packet_deserialize<This: CollisionGroupListPacket + ?Sized>(
    this: &This,
    buffer: &[u8],
    max_size: u32,
    read: &mut u32,
) -> PacketResult {
    let base = this.collision_group_list_packet_base();
    this.begin_read(buffer, max_size);
    base.groups.borrow_mut().clear();
    let mut count = 0u16;
    if !this.read_u_int16(&mut count) {
        return this.cursor().error.get();
    }
    for _ in 0..count {
        let mut group = CollisionGroupState::default();
        if !this.read_u_int16(&mut group.id) || !this.read_single(&mut group.health) {
            return this.cursor().error.get();
        }
        base.groups.borrow_mut().push(group);
    }
    this.end_read(read)
}
