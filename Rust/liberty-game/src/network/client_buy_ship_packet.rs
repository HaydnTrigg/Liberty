use crate::common::GoodId;
use crate::network::EquipmentListPacket;
use crate::network::EquipmentListPacketBase;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientBuyShipPacket {
    pub this: Weak<Self>,
    pub base: EquipmentListPacketBase,
    pub package: Cell<GoodId>,
}

impl ClientBuyShipPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EquipmentListPacketBase::new(),
            package: Cell::new(GoodId::none()),
        });
        packet.set_type(PacketType::BuyShip);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientBuyShipPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.package.get())
            || !self.serialize_list()
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.package, |value| self.read_id(value)) || !self.deserialize_list() {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}

impl EquipmentListPacket for ClientBuyShipPacket {
    fn equipment_list_packet_base(&self) -> &EquipmentListPacketBase {
        &self.base
    }
    fn equipment_list_packet_rc(&self) -> Rc<dyn EquipmentListPacket> {
        self.rc()
    }
}
