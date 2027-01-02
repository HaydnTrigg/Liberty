use crate::GameRandom;
use crate::common::Archetype;
use crate::common::ArchetypeEquippedObject;
use crate::common::ArchetypeRoot;
use crate::common::ClientId;
use crate::common::IdMaker;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::Timing;
use crate::common::Universe;
use crate::common::ai::BehaviorManager;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::MissionKind;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::NpcShip;
use crate::server::DestroyType;
use crate::server::NewShipInfo;
use crate::server::Reputations;
use crate::server::ServerModule;
use crate::server::StarSystem;
use crate::server::space::ServerObject;
use crate::server::space::ServerSpace;
use crate::server::space::SpaceObjects;
use glam::Mat3;
use glam::Quat;
use glam::Vec3;
use liberty_files::file_systems::FileSystem;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::collections::HashMap;
use std::fmt::Write;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy, PartialEq, Debug)]
pub enum TestCommand {
    Protect,
    Trust,
    OpenGates,
    NoTradeLaneAttacks,
    ForceMission(MissionKind, i32),
    Seed(i32),
    Ram(ObjectId),
    Feeling(ReputationGroupId, f32),
    Earn(i32),
    Relocate,
    ForceTradeLaneAttacks,
    KillLaneAttackLeader,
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
            Self::Ram(target) => [6, target.value, 0],
            Self::Feeling(group, feeling) => [7, group.value, feeling.to_bits()],
            Self::Earn(amount) => [8, amount as u32, 0],
            Self::Relocate => [9, 0, 0],
            Self::ForceTradeLaneAttacks => [10, 0, 0],
            Self::KillLaneAttackLeader => [11, 0, 0],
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
            6 => Some(Self::Ram(ObjectId { value: first })),
            7 => Some(Self::Feeling(
                ReputationGroupId::new(first),
                f32::from_bits(second),
            )),
            8 => Some(Self::Earn(first as i32)),
            9 => Some(Self::Relocate),
            10 => Some(Self::ForceTradeLaneAttacks),
            11 => Some(Self::KillLaneAttackLeader),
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
    forced_trade_lane_attacks: bool,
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
    static TEST_SERVER_LANE_ATTACK: RefCell<LaneAttackWatch> = RefCell::new(LaneAttackWatch {
        path: std::env::var("LIBERTY_TEST_LANE_ATTACK").ok().filter(|path| !path.is_empty()),
        ships: Vec::new(),
        time: 0.0,
    });
    static TEST_SERVER_STREAM: Option<String> = std::env::var("LIBERTY_TEST_STREAM").ok().filter(|path| !path.is_empty());
    static TEST_SERVER_JITTER: RefCell<JitterTruth> = RefCell::new(JitterTruth {
        path: std::env::var("LIBERTY_TEST_JITTER_SERVER").ok().filter(|path| !path.is_empty()),
        text: String::new(),
        wall: 0.0,
        frames: 0,
    });
}

struct LaneAttackWatch {
    path: Option<String>,
    ships: Vec<Weak<NpcShip>>,
    time: f64,
}

struct JitterTruth {
    path: Option<String>,
    text: String,
    wall: f64,
    frames: u32,
}

pub struct TestServer;

impl TestServer {
    pub const CENSUS_PERIOD: f64 = 1.0;
    pub const CENSUS_RANGES: [f32; 2] = [5000.0, 10000.0];
    pub const RAM_SIDE: f32 = 100.0;
    pub const RAM_AHEAD: f32 = 400.0;
    pub const RAM_SPEED: f32 = 150.0;
    pub const RELOCATE_OFFSET: Vec3 = Vec3::new(0.0, 5000.0, 0.0);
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
                TestCommand::ForceTradeLaneAttacks => settings.forced_trade_lane_attacks = true,
                TestCommand::ForceMission(kind, seed) => {
                    settings.forced_mission = Some((kind, seed))
                }
                TestCommand::Seed(seed) => GameRandom::seed(seed),
                TestCommand::Ram(_)
                | TestCommand::Feeling(..)
                | TestCommand::Earn(_)
                | TestCommand::Relocate
                | TestCommand::KillLaneAttackLeader => {}
            }
        });
        match command {
            TestCommand::Ram(target) => Self::ram(client, target),
            TestCommand::Relocate => Self::relocate(client),
            TestCommand::KillLaneAttackLeader => Self::kill_lane_attack_leader(),
            TestCommand::Feeling(group, feeling) => Reputations::set_reputation(
                ServerModule::current().players.get(client).get_reputation(),
                group,
                feeling,
            ),
            TestCommand::Earn(amount) => ServerModule::current()
                .players
                .get(client)
                .adjust_cash(amount, true),
            _ => {}
        }
        Self::protect();
    }
    pub fn ram_starts(position: Vec3, orientation: Mat3, target: ObjectId) -> Vec<Vec3> {
        let side = orientation.x_axis * Self::RAM_SIDE;
        if target == ObjectId::none() {
            let meeting = position - orientation.z_axis * Self::RAM_AHEAD;
            vec![meeting + side, meeting - side]
        } else {
            vec![position + side]
        }
    }
    fn ram(client: ClientId, target: ObjectId) {
        let Some(ship) =
            ServerSpace::find_game_object(ServerModule::current().players.get(client).ship.get())
        else {
            return;
        };
        let Some(system) = ship.get_system() else {
            return;
        };
        let starts = Self::ram_starts(ship.get_position(), ship.get_orientation(), target);
        let aims: Vec<Vec3> = if target == ObjectId::none() {
            starts.iter().rev().copied().collect()
        } else if let Some(object) = system.find(target) {
            vec![object.get_position()]
        } else {
            return;
        };
        for (start, aim) in starts.into_iter().zip(aims) {
            Self::create_ram_ship(
                &system,
                &ship,
                start,
                (aim - start).normalize() * Self::RAM_SPEED,
            );
        }
    }
    fn relocate(client: ClientId) {
        let id = ServerModule::current().players.get(client).ship.get();
        let Some(ship) = ServerSpace::find_game_object(id) else {
            return;
        };
        let Some(system) = ship.get_system() else {
            return;
        };
        SpaceObjects::relocate(
            id,
            system.get_id(),
            ship.get_position() + Self::RELOCATE_OFFSET,
            ship.get_orientation(),
        );
    }
    fn create_ram_ship(
        system: &StarSystem,
        like: &Rc<dyn ServerObject>,
        position: Vec3,
        velocity: Vec3,
    ) {
        let Some(archetype) =
            Archetype::get_ship(like.common_simple_object().get_archetype().get_id())
        else {
            return;
        };
        let create = NewShipInfo::new();
        create.info.base.archetype_id.set(archetype.get_id());
        create
            .info
            .base
            .hit_points
            .set(Archetype::get_max_hit_points(archetype.get_id()));
        create.info.base.position.set(position);
        create
            .info
            .base
            .orientation
            .set(Quat::from_mat3(&like.get_orientation()));
        create.info.velocity.set(velocity);
        create.info.owner_player.set(ClientId::none());
        archetype.get_undamaged_collision_group_list(
            &mut create.info.base.collision_groups.borrow_mut(),
        );
        create
            .info
            .base
            .id
            .set(IdMaker::get_instance().allocate_object_id());
        system.create_ship(&create);
    }
    pub fn update(seconds: f32) {
        Self::protect();
        Self::census(seconds);
        Self::lane_attack_log(seconds);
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
    pub fn frame_begun() {
        TEST_SERVER_JITTER.with(|truth| truth.borrow_mut().wall = Self::wall_clock());
    }
    pub fn jitter_truth(system: &StarSystem) {
        const RANGE: f32 = 1500.0;
        const FLUSH_FRAMES: u32 = 60;
        TEST_SERVER_JITTER.with(|truth| {
            let mut truth = truth.borrow_mut();
            let Some(path) = truth.path.clone() else {
                return;
            };
            let centres: Vec<Vec3> = system
                .observers
                .borrow()
                .iter()
                .map(|observer| observer.position.get())
                .collect();
            if centres.is_empty() {
                return;
            }
            let module = ServerModule::current();
            let wall = truth.wall;
            let _ = writeln!(
                truth.text,
                "T\t{wall:.6}\t{:.6}\t{:.6}",
                Timing::get_global_time() + module.unelapsed_time.get(),
                Timing::get_global_time()
            );
            let ships = system.ships.borrow().clone();
            for object in ships.get_enumerator() {
                let position = object.get_position();
                if !centres
                    .iter()
                    .any(|centre| centre.distance(position) < RANGE)
                {
                    continue;
                }
                let owned = object.common_simple_object().get_owner_player() != ClientId::none();
                let _ = writeln!(
                    truth.text,
                    "O\t{}\t{}\t{:.4}\t{:.4}\t{:.4}",
                    object.get_id().value,
                    u8::from(owned),
                    position.x,
                    position.y,
                    position.z
                );
            }
            truth.frames += 1;
            if truth.frames.is_multiple_of(FLUSH_FRAMES) {
                let _ = FileSystem::append_all_bytes(&path, truth.text.as_bytes());
                truth.text.clear();
            }
        });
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
    pub fn trade_lane_attacks_forced(client: ClientId) -> bool {
        Self::settings(client).forced_trade_lane_attacks
    }
    pub fn lane_attackers(ships: &[Rc<NpcShip>]) {
        TEST_SERVER_LANE_ATTACK.with(|watch| {
            watch
                .borrow_mut()
                .ships
                .extend(ships.iter().map(Rc::downgrade))
        });
    }
    fn live_lane_attackers() -> Vec<Rc<NpcShip>> {
        TEST_SERVER_LANE_ATTACK.with(|watch| {
            let mut watch = watch.borrow_mut();
            watch.ships.retain(|ship| {
                ship.upgrade()
                    .is_some_and(|ship| ServerSpace::get_live_object(ship.get_id()).is_some())
            });
            watch.ships.iter().filter_map(Weak::upgrade).collect()
        })
    }
    fn kill_lane_attack_leader() {
        if let Some(leader) = Self::live_lane_attackers().into_iter().find(|ship| {
            ship.get_leader_id() != -1
                && !NpcDirectivesBase::is_follower(&(ship.clone() as Rc<dyn NpcDirectives>))
        }) {
            SpaceObjects::destroy(leader.get_id(), DestroyType::Fuse);
        }
    }
    fn lane_attack_log(seconds: f32) {
        let path = TEST_SERVER_LANE_ATTACK.with(|watch| {
            let mut watch = watch.borrow_mut();
            watch.time += seconds as f64;
            watch.path.clone()
        });
        let Some(path) = path else {
            return;
        };
        let time = TEST_SERVER_LANE_ATTACK.with(|watch| watch.borrow().time);
        let mut text = String::new();
        for ship in Self::live_lane_attackers() {
            let npc = ship.clone() as Rc<dyn NpcDirectives>;
            let Some(object) = ServerSpace::get_live_object(ship.get_id()) else {
                continue;
            };
            let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
                continue;
            };
            let position = object.get_position();
            let player = ContentModule::current()
                .players
                .borrow()
                .values()
                .filter_map(|player| player.get_ship())
                .map(|player| player.get_position().distance(position))
                .fold(f32::INFINITY, f32::min);
            let mut throttle = 0.0;
            object.get_throttle(&mut throttle);
            let directive = manager.get_current_directive();
            let npc_directive = npc
                .npc_directives_base()
                .current
                .borrow()
                .as_ref()
                .map(|directive| directive.get_directive_type());
            let _ = writeln!(
                text,
                "{time:.3}\t{}\t{}\t{}\t{:.0},{:.0},{:.0}\t{:.1}\t{throttle:.2}\t{player:.0}\t{:?}\t{:?}/{:?}/{:?}\t{:?}\t{:?}\t{:?}\t{}",
                ship.get_id().value,
                if NpcDirectivesBase::is_follower(&npc) {
                    "follower"
                } else {
                    "leader"
                },
                manager
                    .pilot
                    .formation
                    .get_formation_leader()
                    .map_or(0, |leader| leader.get_id().value),
                position.x,
                position.y,
                position.z,
                object.get_velocity().length(),
                manager.current_behavior.get(),
                directive.kind.get(),
                directive.behavior.get(),
                directive.fire_weapons.get(),
                npc_directive,
                ship.get_behavior_type(),
                manager.pilot.targets.mode.get(),
                manager
                    .pilot
                    .targets
                    .get_target()
                    .map_or(0, |target| target.get_id().value),
            );
        }
        if !text.is_empty() {
            let _ = FileSystem::append_all_bytes(&path, text.as_bytes());
        }
    }
    pub fn forced_mission(client: ClientId) -> Option<(MissionKind, i32)> {
        Self::settings(client).forced_mission
    }
}
