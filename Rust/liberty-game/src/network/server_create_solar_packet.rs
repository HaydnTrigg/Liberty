use crate::common::FormattedText;
use crate::common::ReputationGroupId;
use crate::network::CreateObjectPacket;
use crate::network::CreateObjectPacketBase;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerCreateSolarPacket {
    pub this: Weak<Self>,
    pub base: CreateObjectPacketBase,
    pub flagged: Cell<bool>,
    pub first_name: Rc<FormattedText>,
    pub second_name: Rc<FormattedText>,
    pub affiliation: Cell<ReputationGroupId>,
    pub attitude: Cell<f32>,
}

impl ServerCreateSolarPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: CreateObjectPacketBase::new(),
            flagged: Cell::new(false),
            first_name: FormattedText::new(),
            second_name: FormattedText::new(),
            affiliation: Cell::new(ReputationGroupId::default()),
            attitude: Cell::new(0.0),
        });
        packet.set_type(PacketType::CreateSolar);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerCreateSolarPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.serialize_object()
            || !self.write_bool(self.flagged.get())
        {
            return PacketResult::WriteFailed;
        }
        if !self.write_id(&self.affiliation.get())
            || !self.write_s_byte(PacketBase::pack_unit(self.attitude.get()))
            || !self.write_formatted_text(&self.first_name)
            || !self.write_formatted_text(&self.second_name)
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !self.deserialize_object() || !read_cell(&self.flagged, |value| self.read_bool(value)) {
            return self.cursor().error.get();
        }
        let mut packed_attitude = 0i8;
        if !read_cell(&self.affiliation, |value| self.read_id(value))
            || !self.read_s_byte(&mut packed_attitude)
        {
            return self.cursor().error.get();
        }
        self.attitude.set(PacketBase::unpack_unit(packed_attitude));
        if !self.read_formatted_text(&self.first_name)
            || !self.read_formatted_text(&self.second_name)
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}

impl CreateObjectPacket for ServerCreateSolarPacket {
    fn create_object_packet_base(&self) -> &CreateObjectPacketBase {
        &self.base
    }
    fn create_object_packet_rc(&self) -> Rc<dyn CreateObjectPacket> {
        self.rc()
    }
}
