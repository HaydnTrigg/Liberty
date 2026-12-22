use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketEquipItem;
use crate::network::PacketEquipList;
use crate::network::PacketResult;
use std::rc::Rc;

pub struct EquipmentListPacketBase {
    pub base: PacketBase,
    pub equipment: Rc<PacketEquipList>,
}

impl EquipmentListPacketBase {
    pub fn new() -> Self {
        Self {
            base: PacketBase::new(),
            equipment: PacketEquipList::new(),
        }
    }
}

impl Default for EquipmentListPacketBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait EquipmentListPacket: Packet {
    fn equipment_list_packet_base(&self) -> &EquipmentListPacketBase;
    fn equipment_list_packet_rc(&self) -> Rc<dyn EquipmentListPacket>;
    fn serialize_list(&self) -> bool {
        let items = self.equipment_list_packet_base().equipment.get_items();
        if !self.write_u_int16(items.len() as u16) {
            return false;
        }
        for item in &items {
            if !self.write_equip_item(item) {
                return false;
            }
        }
        true
    }
    fn deserialize_list(&self) -> bool {
        let mut count = 0u16;
        if !self.read_u_int16(&mut count) {
            return false;
        }
        for _ in 0..count {
            let item = PacketEquipItem::new();
            if !self.read_equip_item(&item) {
                return false;
            }
            self.equipment_list_packet_base().equipment.add(&item);
        }
        true
    }
}

pub fn equipment_list_packet_serialize<This: EquipmentListPacket + ?Sized>(
    this: &This,
    buffer: &mut [u8],
    max_size: u32,
    written: &mut u32,
) -> PacketResult {
    if !this.begin_write(max_size) || !this.serialize_list() {
        return PacketResult::WriteFailed;
    }
    this.end_write(buffer, written)
}

pub fn equipment_list_packet_deserialize<This: EquipmentListPacket + ?Sized>(
    this: &This,
    buffer: &[u8],
    max_size: u32,
    read: &mut u32,
) -> PacketResult {
    this.begin_read(buffer, max_size);
    if !this.deserialize_list() {
        return this.cursor().error.get();
    }
    this.end_read(read)
}
