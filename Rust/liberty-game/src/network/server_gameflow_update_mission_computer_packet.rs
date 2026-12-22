use crate::common::MissionVendorProperties;
use crate::content::MissionKind;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerGameflowUpdateMissionComputerPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub mission: Rc<MissionVendorProperties>,
}

impl ServerGameflowUpdateMissionComputerPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            mission: MissionVendorProperties::new(),
        });
        packet.set_type(PacketType::GameflowUpdateMissionComputer);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerGameflowUpdateMissionComputerPacket {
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
        let mission = &self.mission;
        if !self.write_u_int32(0)
            || !self.write_u_int32(mission.id.get())
            || !self.write_id(&mission.base_2.get())
            || !self.write_u_int32(mission.offer_id.get())
            || !self.write_u_int32(mission.response_type.get() as u32)
            || !self.write_u_int32((mission.mission_type.get().0 as u32).wrapping_add(1))
            || !self.write_formatted_text(&mission.destination)
            || !self.write_formatted_text(&mission.title)
            || !self.write_formatted_text(&mission.text)
            || !self.write_u_int32(mission.reward.get())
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
        let mission = &self.mission;
        let mut kind_plus_one = 0u32;
        if !read_cell(&mission.id, |value| self.read_u_int32(value))
            || !read_cell(&mission.base_2, |value| self.read_id(value))
            || !read_cell(&mission.offer_id, |value| self.read_u_int32(value))
            || !read_cell(&mission.response_type, |value| self.read_enum(value))
            || !self.read_u_int32(&mut kind_plus_one)
            || !self.read_formatted_text(&mission.destination)
            || !self.read_formatted_text(&mission.title)
            || !self.read_formatted_text(&mission.text)
            || !read_cell(&mission.reward, |value| self.read_u_int32(value))
        {
            return self.cursor().error.get();
        }
        mission
            .mission_type
            .set(MissionKind(kind_plus_one.wrapping_sub(1) as u8));
        if self.cursor().size.get() != end {
            return PacketResult::InvalidArgument;
        }
        self.end_read(read)
    }
}
