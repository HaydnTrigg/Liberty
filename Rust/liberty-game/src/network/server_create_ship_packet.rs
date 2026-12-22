use crate::Text;
use crate::common::ClientId;
use crate::common::FormattedText;
use crate::common::ReputationGroupId;
use crate::network::CreateObjectPacket;
use crate::network::CreateObjectPacketBase;
use crate::network::CreateShipFlags;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::PacketVector;
use crate::network::read_cell;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerCreateShipPacket {
    pub this: Weak<Self>,
    pub base: CreateObjectPacketBase,
    pub using_tradelane: Cell<bool>,
    pub velocity: Cell<PacketVector>,
    pub owner_player: Cell<ClientId>,
    pub rank: Cell<u8>,
    pub group_id: Cell<u16>,
    pub first_name: Rc<FormattedText>,
    pub second_name: Rc<FormattedText>,
    pub name: RefCell<Option<String>>,
    pub affiliation: Cell<ReputationGroupId>,
    pub attitude: Cell<f32>,
    pub flagged: Cell<bool>,
}

impl ServerCreateShipPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: CreateObjectPacketBase::new(),
            using_tradelane: Cell::new(false),
            velocity: Cell::new(PacketVector::default()),
            owner_player: Cell::new(ClientId::default()),
            rank: Cell::new(0),
            group_id: Cell::new(0),
            first_name: FormattedText::new(),
            second_name: FormattedText::new(),
            name: RefCell::new(None),
            affiliation: Cell::new(ReputationGroupId::default()),
            attitude: Cell::new(0.0),
            flagged: Cell::new(false),
        });
        packet.set_type(PacketType::CreateShip);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_name(&self, name: Option<&str>) {
        if let Some(name) = name {
            let units: Vec<u16> = name.encode_utf16().collect();
            *self.name.borrow_mut() = Some(Text::before_nul(&units));
        }
    }
}

impl Packet for ServerCreateShipPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let mut flags = CreateShipFlags::default();
        if self.using_tradelane.get() {
            flags |= CreateShipFlags::UsingTradelane;
        }
        if self.owner_player.get() != ClientId::none() {
            flags |= CreateShipFlags::Player;
        }
        if self.flagged.get() {
            flags |= CreateShipFlags::Flagged;
        }

        if !self.begin_write(max_size)
            || !self.serialize_object()
            || !self.write_byte(flags.bits())
            || !self.write_vector(self.velocity.get())
            || !self.write_byte(self.rank.get())
        {
            return PacketResult::WriteFailed;
        }

        if flags.contains(CreateShipFlags::Player) {
            let text: Vec<u16> = self
                .name
                .borrow()
                .as_deref()
                .unwrap_or("")
                .encode_utf16()
                .collect();
            if !self.write_byte(self.owner_player.get().value as u8)
                || !self.write_u_int16(self.group_id.get())
                || !self.write_byte(text.len() as u8)
                || !self.write_chars(&text, text.len() as u32)
            {
                return PacketResult::WriteFailed;
            }
        } else if !self.write_formatted_text(&self.first_name)
            || !self.write_formatted_text(&self.second_name)
        {
            return PacketResult::WriteFailed;
        }

        if !self.write_id(&self.affiliation.get())
            || !self.write_s_byte(PacketBase::pack_unit(self.attitude.get()))
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut bits = 0u8;
        if !self.deserialize_object() || !self.read_byte(&mut bits) {
            return self.cursor().error.get();
        }
        let flags = CreateShipFlags(bits);
        if flags.contains(CreateShipFlags::UsingTradelane) {
            self.using_tradelane.set(true);
        }
        if flags.contains(CreateShipFlags::Flagged) {
            self.flagged.set(true);
        }
        if !read_cell(&self.velocity, |value| self.read_vector(value))
            || !read_cell(&self.rank, |value| self.read_byte(value))
        {
            return self.cursor().error.get();
        }

        if flags.contains(CreateShipFlags::Player) {
            let mut owner = 0u8;
            if !self.read_byte(&mut owner)
                || !read_cell(&self.group_id, |value| self.read_u_int16(value))
            {
                return self.cursor().error.get();
            }
            self.owner_player.set(ClientId::new(owner as u32));
            let mut length = 0i8;
            if !self.read_s_byte(&mut length) {
                return self.cursor().error.get();
            }
            let mut text = String::new();
            if !self.read_chars(&mut text, length as i32 as u32) {
                return self.cursor().error.get();
            }
            let units: Vec<u16> = text.encode_utf16().collect();
            *self.name.borrow_mut() = Some(Text::before_nul(&units));
        } else if !self.read_formatted_text(&self.first_name)
            || !self.read_formatted_text(&self.second_name)
        {
            return self.cursor().error.get();
        }

        let mut packed_attitude = 0i8;
        if !read_cell(&self.affiliation, |value| self.read_id(value))
            || !self.read_s_byte(&mut packed_attitude)
        {
            return self.cursor().error.get();
        }
        self.attitude.set(PacketBase::unpack_unit(packed_attitude));
        self.end_read(read)
    }
}

impl CreateObjectPacket for ServerCreateShipPacket {
    fn create_object_packet_base(&self) -> &CreateObjectPacketBase {
        &self.base
    }
    fn create_object_packet_rc(&self) -> Rc<dyn CreateObjectPacket> {
        self.rc()
    }
}
