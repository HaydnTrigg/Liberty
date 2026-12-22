use crate::Text;
use crate::common::ClientId;
use crate::common::IGameId;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::SystemId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerMiscellaneousObjectUpdatePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub player: Cell<Option<ClientId>>,
    pub ship: Cell<Option<ObjectId>>,
    pub rank: Cell<Option<u16>>,
    pub system: Cell<Option<SystemId>>,
    pub group: Cell<Option<u32>>,
    pub mission: Cell<Option<(u32, ClientId)>>,
    pub message_of_the_day: RefCell<Option<String>>,
    pub affiliation: Cell<Option<ReputationGroupId>>,
    pub formation: RefCell<Option<Vec<ObjectId>>>,
}

impl ServerMiscellaneousObjectUpdatePacket {
    const GROUP_FIELD: u16 = 1;
    const MISSION_FIELD: u16 = 2;
    const PLAYER_FIELD: u16 = 4;
    const SHIP_FIELD: u16 = 8;
    const MESSAGE_OF_THE_DAY_FIELD: u16 = 16;
    const AFFILIATION_FIELD: u16 = 32;
    const RANK_FIELD: u16 = 64;
    const SYSTEM_FIELD: u16 = 128;
    const FORMATION_FIELD: u16 = 256;
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            player: Cell::new(None),
            ship: Cell::new(None),
            rank: Cell::new(None),
            system: Cell::new(None),
            group: Cell::new(None),
            mission: Cell::new(None),
            message_of_the_day: RefCell::new(None),
            affiliation: Cell::new(None),
            formation: RefCell::new(None),
        });
        packet.set_type(PacketType::MiscellaneousObjectUpdate);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn read_field(&self, fields: u16, field: u16, value: &mut Option<u32>) -> bool {
        if (fields & field) == 0 {
            return true;
        }
        let mut number = 0u32;
        if !self.read_u_int32(&mut number) {
            return false;
        }
        *value = Some(number);
        true
    }
    fn read_field_value<T: IGameId<T> + 'static>(
        &self,
        fields: u16,
        field: u16,
        value: &mut Option<T>,
    ) -> bool {
        let mut number = None;
        if !self.read_field(fields, field, &mut number) {
            return false;
        }
        if let Some(id) = number {
            *value = Some(T::create(id));
        }
        true
    }
}

impl Packet for ServerMiscellaneousObjectUpdatePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let message_of_the_day = self.message_of_the_day.borrow().clone();
        let formation = self.formation.borrow().clone();
        let fields = (if self.ship.get().is_some() {
            Self::SHIP_FIELD
        } else {
            0
        }) | (if self.player.get().is_some() {
            Self::PLAYER_FIELD
        } else {
            0
        }) | (if self.group.get().is_some() {
            Self::GROUP_FIELD
        } else {
            0
        }) | (if self.mission.get().is_some() {
            Self::MISSION_FIELD
        } else {
            0
        }) | (if message_of_the_day.is_some() {
            Self::MESSAGE_OF_THE_DAY_FIELD
        } else {
            0
        }) | (if self.affiliation.get().is_some() {
            Self::AFFILIATION_FIELD
        } else {
            0
        }) | (if self.rank.get().is_some() {
            Self::RANK_FIELD
        } else {
            0
        }) | (if self.system.get().is_some() {
            Self::SYSTEM_FIELD
        } else {
            0
        }) | (if formation.is_some() {
            Self::FORMATION_FIELD
        } else {
            0
        });
        if !self.begin_write(max_size)
            || !self.write_u_int16(fields)
            || self.ship.get().is_some_and(|ship| !self.write_id(&ship))
            || self
                .player
                .get()
                .is_some_and(|player| !self.write_id(&player))
            || self
                .group
                .get()
                .is_some_and(|group| !self.write_u_int32(group))
            || self
                .mission
                .get()
                .is_some_and(|(id, set_by)| !self.write_u_int32(id) || !self.write_id(&set_by))
        {
            return PacketResult::WriteFailed;
        }
        if let Some(message_of_the_day) = &message_of_the_day {
            let units: Vec<u16> = message_of_the_day.encode_utf16().collect();
            let length = units.len() as u16;
            if !self.write_u_int16(length) || !self.write_chars(&units, length as u32) {
                return PacketResult::WriteFailed;
            }
        }
        if self
            .affiliation
            .get()
            .is_some_and(|affiliation| !self.write_id(&affiliation))
            || self
                .rank
                .get()
                .is_some_and(|rank| !self.write_u_int16(rank))
            || self
                .system
                .get()
                .is_some_and(|system| !self.write_id(&system))
        {
            return PacketResult::WriteFailed;
        }
        if let Some(formation) = &formation {
            if !self.write_byte(formation.len() as u8) {
                return PacketResult::WriteFailed;
            }
            for formation_ship in formation {
                if !self.write_id(formation_ship) {
                    return PacketResult::WriteFailed;
                }
            }
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut fields = 0u16;
        if !self.read_u_int16(&mut fields)
            || !read_cell(&self.ship, |value| {
                self.read_field_value(fields, Self::SHIP_FIELD, value)
            })
            || !read_cell(&self.player, |value| {
                self.read_field_value(fields, Self::PLAYER_FIELD, value)
            })
            || !read_cell(&self.group, |value| {
                self.read_field(fields, Self::GROUP_FIELD, value)
            })
        {
            return self.cursor().error.get();
        }
        if (fields & Self::MISSION_FIELD) != 0 {
            let mut id = 0u32;
            let mut set_by = ClientId::none();
            if !self.read_u_int32(&mut id) || !self.read_id(&mut set_by) {
                return self.cursor().error.get();
            }
            self.mission.set(Some((id, set_by)));
        }
        if (fields & Self::MESSAGE_OF_THE_DAY_FIELD) != 0 {
            let mut length = 0u16;
            let mut text = String::new();
            if !self.read_u_int16(&mut length) || !self.read_chars(&mut text, length as u32) {
                return self.cursor().error.get();
            }
            *self.message_of_the_day.borrow_mut() =
                Some(Text::before_nul(&text.encode_utf16().collect::<Vec<u16>>()));
        }
        if !read_cell(&self.affiliation, |value| {
            self.read_field_value(fields, Self::AFFILIATION_FIELD, value)
        }) {
            return self.cursor().error.get();
        }
        if (fields & Self::RANK_FIELD) != 0 {
            let mut rank = 0u16;
            if !self.read_u_int16(&mut rank) {
                return self.cursor().error.get();
            }
            self.rank.set(Some(rank));
        }
        if !read_cell(&self.system, |value| {
            self.read_field_value(fields, Self::SYSTEM_FIELD, value)
        }) {
            return self.cursor().error.get();
        }
        if (fields & Self::FORMATION_FIELD) != 0 {
            let mut count = 0u8;
            if !self.read_byte(&mut count) {
                return self.cursor().error.get();
            }
            let mut formation = Vec::new();
            for _ in 0..count as u32 {
                let mut formation_ship = ObjectId::none();
                if !self.read_id(&mut formation_ship) {
                    *self.formation.borrow_mut() = Some(formation);
                    return self.cursor().error.get();
                }
                formation.push(formation_ship);
            }
            *self.formation.borrow_mut() = Some(formation);
        }
        self.end_read(read)
    }
}
