use crate::GameRandom;
use crate::common::ClientId;
use crate::common::Timing;
use crate::common::Universe;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::MissionKind;
use crate::server::ServerModule;
use crate::server::StarSystem;
use crate::server::space::SpaceObjects;
use glam::Quat;
use liberty_files::file_systems::FileSystem;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::collections::HashMap;
use std::fmt::Write;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum TestCommand {
    Protect,
    Trust,
    OpenGates,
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
            Self::OpenGates => [5, 0, 0],
        }
    }
    pub fn from_values([kind, first, second]: [u32; 3]) -> Option<Self> {
        match kind {
            0 => Some(Self::Protect),
            1 => Some(Self::NoTradeLaneAttacks),
            2 => Some(Self::ForceMission(MissionKind(first as u8), second as i32)),
            3 => Some(Self::Seed(first as i32)),
            4 => Some(Self::Trust),
            5 => Some(Self::OpenGates),
            _ => None,
        }
    }
}

#[derive(Clone, Copy, Default)]
struct TestSettings {
    protected: bool,
    trusted: bool,
    gates_open: bool,
    no_trade_lane_attacks: bool,
    forced_mission: Option<(MissionKind, i32)>,
}

struct TestCensus {
    path: Option<String>,
    time: f64,
    next: f64,
}

thread_local! {
    static TEST_SERVER_SETTINGS: RefCell<HashMap<String, TestSettings>> = RefCell::new(HashMap::new());
    static TEST_SERVER_CENSUS: RefCell<TestCensus> = RefCell::new(TestCensus {
        path: std::env::var("LIBERTY_TEST_CENSUS").ok().filter(|path| !path.is_empty()),
        time: 0.0,
        next: 0.0,
    });
    static TEST_SERVER_STREAM: Option<String> = std::env::var("LIBERTY_TEST_STREAM").ok().filter(|path| !path.is_empty());
}

pub struct TestServer;

impl TestServer {
    pub const CENSUS_PERIOD: f64 = 1.0;
    pub const CENSUS_RANGES: [f32; 2] = [5000.0, 10000.0];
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
                TestCommand::OpenGates => settings.gates_open = true,
                TestCommand::NoTradeLaneAttacks => settings.no_trade_lane_attacks = true,
                TestCommand::ForceMission(kind, seed) => {
                    settings.forced_mission = Some((kind, seed))
                }
                TestCommand::Seed(seed) => GameRandom::seed(seed),
            }
        });
        Self::protect();
    }
    pub fn update(seconds: f32) {
        Self::protect();
        Self::census(seconds);
    }
    pub fn protect() {
        let players = ServerModule::current().players.clone();
        for client in players.client_ids() {
            if players.is_logged_in(client) && Self::settings(client).protected {
                SpaceObjects::set_invulnerability(players.get(client).ship.get(), true, true, 0.0);
            }
        }
    }
    fn census(seconds: f32) {
        TEST_SERVER_CENSUS.with(|census| {
            let mut census = census.borrow_mut();
            let Some(path) = census.path.clone() else {
                return;
            };
            census.time += seconds as f64;
            if census.time < census.next {
                return;
            }
            census.next = ((census.time / Self::CENSUS_PERIOD).floor() + 1.0) * Self::CENSUS_PERIOD;
            let mut text = String::new();
            let players: Vec<_> = ContentModule::current()
                .players
                .borrow()
                .values()
                .cloned()
                .collect();
            for player in players {
                let (Some(ship), Some(system)) = (player.get_ship(), player.get_system()) else {
                    continue;
                };
                let Some(nickname) =
                    Universe::get_system(system.get_id()).and_then(|info| info.get_nickname())
                else {
                    continue;
                };
                let position = ship.get_position();
                let ships = system.ships.borrow();
                let counts = Self::CENSUS_RANGES.map(|range| {
                    ships
                        .iter()
                        .filter(|npc| npc.get_position().distance(position) <= range)
                        .count()
                });
                let _ = writeln!(
                    text,
                    "{:.0}\t{}\t{}\t{}\t{}",
                    census.time,
                    Self::account(player.client),
                    nickname,
                    counts[0],
                    counts[1]
                );
            }
            if !text.is_empty() {
                let _ = FileSystem::append_all_bytes(&path, text.as_bytes());
            }
        });
    }
    pub fn wall_clock() -> f64 {
        std::time::SystemTime::now()
            .duration_since(std::time::UNIX_EPOCH)
            .map_or(0.0, |time| time.as_secs_f64())
    }
    pub fn stream_truth(system: &StarSystem) {
        let Some(path) = TEST_SERVER_STREAM.with(Clone::clone) else {
            return;
        };
        let observers = system.observers.borrow().clone();
        if observers.is_empty() {
            return;
        }
        let mut text = format!(
            "T\t{:.4}\t{}\n",
            Self::wall_clock(),
            system.system().get_nickname().unwrap_or_default()
        );
        let mut objects = BTreeMap::new();
        for observer in &observers {
            let _ = write!(
                text,
                "C\t{}\t{:.4}\t",
                Self::account(observer.client),
                Timing::get_global_time()
            );
            for remote in observer.remotes.borrow().iter() {
                if remote.created.get() {
                    let id = remote.object.get_id().value;
                    let _ = write!(text, "{id},");
                    objects.entry(id).or_insert_with(|| remote.object.clone());
                }
            }
            text.push('\n');
        }
        for (id, object) in objects {
            let position = object.get_position();
            let orientation = Quat::from_mat3(&object.get_orientation());
            let owned = object.common_simple_object().get_owner_player() != ClientId::none();
            let _ = writeln!(
                text,
                "O\t{id}\t{}\t{:.3}\t{:.3}\t{:.3}\t{:.6}\t{:.6}\t{:.6}\t{:.6}",
                u8::from(owned),
                position.x,
                position.y,
                position.z,
                orientation.x,
                orientation.y,
                orientation.z,
                orientation.w
            );
        }
        let _ = FileSystem::append_all_bytes(&path, text.as_bytes());
    }
    pub fn gates_open(client: ClientId) -> bool {
        ServerModule::current().players.is_logged_in(client) && Self::settings(client).gates_open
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
