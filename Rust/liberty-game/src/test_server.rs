use crate::GameRandom;
use crate::common::ClientId;
use crate::content::MissionKind;
use crate::server::ServerModule;
use crate::server::space::SpaceObjects;
use std::cell::RefCell;
use std::collections::HashMap;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum TestCommand {
    Protect,
    Trust,
    NoTradeLaneAttacks,
    ForceMission(MissionKind, i32),
    Seed(i32),
}

impl TestCommand {
    pub fn to_values(self) -> [u32; 3] {
        match self {
            Self::Protect => [0, 0, 0],
            Self::NoTradeLaneAttacks => [1, 0, 0],
            Self::ForceMission(kind, seed) => [2, kind.0 as u32, seed as u32],
            Self::Seed(seed) => [3, seed as u32, 0],
            Self::Trust => [4, 0, 0],
        }
    }
    pub fn from_values([kind, first, second]: [u32; 3]) -> Option<Self> {
        match kind {
            0 => Some(Self::Protect),
            1 => Some(Self::NoTradeLaneAttacks),
            2 => Some(Self::ForceMission(MissionKind(first as u8), second as i32)),
            3 => Some(Self::Seed(first as i32)),
            4 => Some(Self::Trust),
            _ => None,
        }
    }
}

#[derive(Clone, Copy, Default)]
struct TestSettings {
    protected: bool,
    trusted: bool,
    no_trade_lane_attacks: bool,
    forced_mission: Option<(MissionKind, i32)>,
}

thread_local! {
    static TEST_SERVER_SETTINGS: RefCell<HashMap<String, TestSettings>> = RefCell::new(HashMap::new());
}

pub struct TestServer;

impl TestServer {
    fn account(client: ClientId) -> String {
        ServerModule::current()
            .players
            .get(client)
            .account_name
            .borrow()
            .to_ascii_lowercase()
    }
    fn settings(client: ClientId) -> TestSettings {
        let account = Self::account(client);
        TEST_SERVER_SETTINGS
            .with(|settings| settings.borrow().get(&account).copied().unwrap_or_default())
    }
    pub fn run(client: ClientId, command: TestCommand) {
        let account = Self::account(client);
        TEST_SERVER_SETTINGS.with(|settings| {
            let mut settings = settings.borrow_mut();
            let settings = settings.entry(account).or_default();
            match command {
                TestCommand::Protect => settings.protected = true,
                TestCommand::Trust => settings.trusted = true,
                TestCommand::NoTradeLaneAttacks => settings.no_trade_lane_attacks = true,
                TestCommand::ForceMission(kind, seed) => {
                    settings.forced_mission = Some((kind, seed))
                }
                TestCommand::Seed(seed) => GameRandom::seed(seed),
            }
        });
        Self::update();
    }
    pub fn update() {
        let players = ServerModule::current().players.clone();
        for client in players.client_ids() {
            if players.is_logged_in(client) && Self::settings(client).protected {
                SpaceObjects::set_invulnerability(players.get(client).ship.get(), true, true, 0.0);
            }
        }
    }
    pub fn trusted(client: ClientId) -> bool {
        Self::settings(client).trusted
    }
    pub fn trade_lane_attacks(client: ClientId) -> bool {
        !Self::settings(client).no_trade_lane_attacks
    }
    pub fn forced_mission(client: ClientId) -> Option<(MissionKind, i32)> {
        Self::settings(client).forced_mission
    }
}
