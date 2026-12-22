use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use crate::server::PlayerStats;
use crate::server::ReputationRelation;
use crate::server::ShipTypeKills;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonRequestPlayerStatsPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub is_answer: Cell<bool>,
    pub stats: Rc<PlayerStats>,
}

impl CommonRequestPlayerStatsPacket {
    pub const HEADER_SIZE: u32 = 40;
    pub const ENTRY_SIZE: u32 = 8;
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            is_answer: Cell::new(false),
            stats: PlayerStats::new(),
        });
        packet.set_type(PacketType::RequestPlayerStats);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonRequestPlayerStatsPacket {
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
        if !self.is_answer.get() {
            if !self.write_u_int32(0) {
                return PacketResult::WriteFailed;
            }
            return self.end_write(buffer, written);
        }

        let stats = &self.stats;
        let kills = stats.kills.borrow().clone();
        let feelings = stats.feelings.borrow().clone();
        let kill_count = kills.len() as u32;
        let feeling_count = feelings.len() as u32;
        if !self.write_u_int32(
            Self::HEADER_SIZE.wrapping_add(
                kill_count
                    .wrapping_add(feeling_count)
                    .wrapping_mul(Self::ENTRY_SIZE),
            ),
        ) || !self.write_int32(stats.missions_completed.get())
            || !self.write_single(stats.time_played.get())
            || !self.write_int32(stats.systems_visited.get())
            || !self.write_int32(stats.bases_visited.get())
            || !self.write_int32(stats.holes_visited.get())
            || !self.write_int32(kill_count as i32)
            || !self.write_int32(stats.rank.get())
            || !self.write_int32(stats.worth.get())
            || !self.write_int32(stats.money_to_next_rank.get())
            || !self.write_int32(feeling_count as i32)
        {
            return PacketResult::WriteFailed;
        }
        for kill in &kills {
            if !self.write_id(&kill.ship_archetype) || !self.write_int32(kill.count) {
                return PacketResult::WriteFailed;
            }
        }
        for feeling in &feelings {
            if !self.write_id(&feeling.group) || !self.write_single(feeling.feeling) {
                return PacketResult::WriteFailed;
            }
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut size = 0u32;
        if !self.read_u_int32(&mut size) {
            return self.cursor().error.get();
        }
        self.is_answer.set(size != 0);
        if !self.is_answer.get() {
            return self.end_read(read);
        }

        let stats = &self.stats;
        let mut kill_count = 0i32;
        let mut feeling_count = 0i32;
        if !read_cell(&stats.missions_completed, |value| self.read_int32(value))
            || !read_cell(&stats.time_played, |value| self.read_single(value))
            || !read_cell(&stats.systems_visited, |value| self.read_int32(value))
            || !read_cell(&stats.bases_visited, |value| self.read_int32(value))
            || !read_cell(&stats.holes_visited, |value| self.read_int32(value))
            || !self.read_int32(&mut kill_count)
            || !read_cell(&stats.rank, |value| self.read_int32(value))
            || !read_cell(&stats.worth, |value| self.read_int32(value))
            || !read_cell(&stats.money_to_next_rank, |value| self.read_int32(value))
            || !self.read_int32(&mut feeling_count)
        {
            return self.cursor().error.get();
        }
        if kill_count < 0
            || feeling_count < 0
            || size as u64
                != Self::HEADER_SIZE as u64
                    + (kill_count as u64 + feeling_count as u64) * Self::ENTRY_SIZE as u64
        {
            return PacketResult::InvalidArgument;
        }
        if !self.can_read((size - Self::HEADER_SIZE) as u64) {
            return self.cursor().error.get();
        }

        let mut kills = stats.kills.borrow().clone();
        kills.resize(kill_count as usize, ShipTypeKills::default());
        let mut result = true;
        for kill in kills.iter_mut() {
            if !self.read_id(&mut kill.ship_archetype) || !self.read_int32(&mut kill.count) {
                result = false;
                break;
            }
        }
        *stats.kills.borrow_mut() = kills;
        if !result {
            return self.cursor().error.get();
        }
        let mut feelings = stats.feelings.borrow().clone();
        feelings.resize(feeling_count as usize, ReputationRelation::default());
        for feeling in feelings.iter_mut() {
            if !self.read_id(&mut feeling.group) || !self.read_single(&mut feeling.feeling) {
                result = false;
                break;
            }
        }
        *stats.feelings.borrow_mut() = feelings;
        if !result {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
