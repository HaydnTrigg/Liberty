use crate::common::PerSide;
use crate::common::Side;
use crate::network::Packet;
use crate::server::BarLines;
use crate::server::Death;
use crate::server::Pause;
use crate::server::RankSource;
use crate::server::Saves;
use crate::server::SystemLifetime;
use std::cell::Cell;

thread_local! {
    static SESSION_SETTINGS_CURRENT: PerSide<Cell<SessionSettings>> = const { [Cell::new(SessionSettings::SINGLE_PLAYER), Cell::new(SessionSettings::DEDICATED_SERVER)] };
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct SessionSettings {
    pub story: bool,
    pub max_players: u32,
    pub pvp: bool,
    pub pause: Pause,
    pub death: Death,
    pub rank_source: RankSource,
    pub level_locked_equipment: bool,
    pub bar_lines: BarLines,
    pub saves: Saves,
    pub difficulty: bool,
    pub system_lifetime: SystemLifetime,
}

impl SessionSettings {
    pub const SINGLE_PLAYER: SessionSettings = SessionSettings {
        story: true,
        max_players: 1,
        pvp: true,
        pause: Pause::Solo,
        death: Death::ReloadCheckpoint,
        rank_source: RankSource::Story,
        level_locked_equipment: true,
        bar_lines: BarLines::SinglePlayer,
        saves: Saves::Slots,
        difficulty: true,
        system_lifetime: SystemLifetime::UnloadWhenEmpty,
    };
    pub const FREEPLAY: SessionSettings = SessionSettings {
        story: false,
        rank_source: RankSource::Worth,
        ..Self::SINGLE_PLAYER
    };
    pub const DEDICATED_SERVER: SessionSettings = SessionSettings {
        story: false,
        max_players: 128,
        pvp: true,
        pause: Pause::Never,
        death: Death::RespawnAtBase,
        rank_source: RankSource::Worth,
        level_locked_equipment: false,
        bar_lines: BarLines::Multiplayer,
        saves: Saves::Accounts,
        difficulty: false,
        system_lifetime: SystemLifetime::Persistent,
    };
    pub fn single_player(story: bool) -> SessionSettings {
        if story {
            Self::SINGLE_PLAYER
        } else {
            Self::FREEPLAY
        }
    }
    pub fn current() -> SessionSettings {
        SESSION_SETTINGS_CURRENT.with(|sides| Side::pick(sides).get())
    }
    pub fn set_current(settings: SessionSettings) {
        SESSION_SETTINGS_CURRENT.with(|sides| Side::pick(sides).set(settings));
    }
    pub fn transfer(&mut self, packet: &impl Packet) {
        packet.transfer_bool(&mut self.story);
        packet.transfer_u32(&mut self.max_players);
        packet.transfer_bool(&mut self.pvp);
        packet.transfer_enum(&mut self.pause);
        packet.transfer_enum(&mut self.death);
        packet.transfer_enum(&mut self.rank_source);
        packet.transfer_bool(&mut self.level_locked_equipment);
        packet.transfer_enum(&mut self.bar_lines);
        packet.transfer_enum(&mut self.saves);
        packet.transfer_bool(&mut self.difficulty);
        packet.transfer_enum(&mut self.system_lifetime);
    }
}

impl Default for SessionSettings {
    fn default() -> Self {
        Self::DEDICATED_SERVER
    }
}
