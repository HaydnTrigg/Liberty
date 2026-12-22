use crate::common::MissionVendorAcceptance;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerGameflowMissionVendorAcceptancePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub acceptance: Rc<MissionVendorAcceptance>,
}

impl ServerGameflowMissionVendorAcceptancePacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            acceptance: MissionVendorAcceptance::new(),
        });
        packet.set_type(PacketType::GameflowMissionVendorAcceptance);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerGameflowMissionVendorAcceptancePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size) {
            return PacketResult::WriteFailed;
        }

        let size_at = self.cursor().position.get();
        let acceptance = &self.acceptance;
        if !self.write_u_int32(0)
            || !self.write_u_int32(acceptance.mission.get())
            || !self.write_id(&acceptance.base_2.get())
            || !self.write_bool(acceptance.accepted.get())
            || !self.write_formatted_text(&acceptance.text)
        {
            return PacketResult::WriteFailed;
        }
        self.write_size_at(size_at);
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut size = 0u32;
        if !self.read_u_int32(&mut size) || !self.can_read(size as u64) {
            return self.cursor().error.get();
        }

        let end = self.cursor().size.get().wrapping_add(size);
        let acceptance = &self.acceptance;
        let mut accepted = 0u8;
        if !read_cell(&acceptance.mission, |value| self.read_u_int32(value))
            || !read_cell(&acceptance.base_2, |value| self.read_id(value))
            || !self.read_byte(&mut accepted)
            || !self.read_formatted_text(&acceptance.text)
        {
            return self.cursor().error.get();
        }
        if self.cursor().size.get() != end {
            return PacketResult::InvalidArgument;
        }
        acceptance.accepted.set(accepted == 1);
        self.end_read(read)
    }
}
