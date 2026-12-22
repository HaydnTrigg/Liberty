use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::server::MissionVendorEmptyReason;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerGameflowMissionVendorWhyEmptyPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub reason: Cell<MissionVendorEmptyReason>,
}

impl ServerGameflowMissionVendorWhyEmptyPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            reason: Cell::new(MissionVendorEmptyReason::HasOffers),
        });
        packet.set_type(PacketType::GameflowMissionVendorWhyEmpty);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerGameflowMissionVendorWhyEmptyPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size) || !self.write_byte(self.reason.get().0 as u8) {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut reason = 0u8;
        if !self.read_byte(&mut reason) {
            return self.cursor().error.get();
        }
        self.reason.set(MissionVendorEmptyReason(reason as i32));
        self.end_read(read)
    }
}
