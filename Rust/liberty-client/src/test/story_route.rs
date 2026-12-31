use crate::bases::CharacterObject;
use crate::bases::LocationController;
use crate::bases::MissionBriefing;
use crate::bases::RoomObject;
use crate::bases::ScriptSequenceController;
use crate::bases::SupportObject;
use crate::common::FormattedStringExtensionsTrait;
use crate::common::Letterbox;
use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::Hud;
use crate::flight::HudContactList;
use crate::flight::HudWaypoint;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::flight::RadioInbox;
use crate::flight::Space;
use crate::flight::Standing;
use crate::interface::ControlNotification;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use crate::screens::MissionMessageMode;
use crate::screens::MissionObjective;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetMissionMessage;
use crate::screens::OfferAnswer;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::CollisionLog;
use crate::test::CombatRoute;
use crate::test::RouteSteps;
use crate::test::Shop;
use crate::test::StoryShop;
use crate::test::TestDriver;
use crate::test::TestDriverFlyStep;
use crate::test::TestRoute;
use crate::test::Trade;
use glam::{Mat3, Vec3};
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseId;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameObject;
use liberty_game::common::GameObjectClass;
use liberty_game::common::Loot;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::PhysicsSystemRayHit;
use liberty_game::common::RoomId;
use liberty_game::common::SimpleObject;
use liberty_game::common::Solar;
use liberty_game::common::SpaceObject;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use liberty_game::common::ai::BehaviorType;
use liberty_game::common::ai::TurnHelper;
use liberty_game::content::ContentModule;
use liberty_game::content::ContentObject;
use liberty_game::content::GenericMission;
use liberty_game::content::StoryState;
use liberty_game::content::mission_scripts::BaseEnterCondition;
use liberty_game::content::mission_scripts::BaseExitCondition;
use liberty_game::content::mission_scripts::CargoScannedCondition;
use liberty_game::content::mission_scripts::ChangeStateAction;
use liberty_game::content::mission_scripts::CharacterSelectCondition;
use liberty_game::content::mission_scripts::CommCompleteCondition;
use liberty_game::content::mission_scripts::CompareToPlaneCondition;
use liberty_game::content::mission_scripts::CutsceneDoneCondition;
use liberty_game::content::mission_scripts::DestroyedCondition;
use liberty_game::content::mission_scripts::DistanceCircleCondition;
use liberty_game::content::mission_scripts::DistanceToPositionCondition;
use liberty_game::content::mission_scripts::DistanceToPositionLabelCondition;
use liberty_game::content::mission_scripts::DistanceToShipCondition;
use liberty_game::content::mission_scripts::EncounterLaunchedCondition;
use liberty_game::content::mission_scripts::HasMissionCondition;
use liberty_game::content::mission_scripts::HealthDecreasedCondition;
use liberty_game::content::mission_scripts::InSpaceCondition;
use liberty_game::content::mission_scripts::InTradelaneCondition;
use liberty_game::content::mission_scripts::InZoneCondition;
use liberty_game::content::mission_scripts::JumpInCompleteCondition;
use liberty_game::content::mission_scripts::JumpgateActivatedCondition;
use liberty_game::content::mission_scripts::LaunchCompleteCondition;
use liberty_game::content::mission_scripts::LocationEnterCondition;
use liberty_game::content::mission_scripts::LocationExitCondition;
use liberty_game::content::mission_scripts::LootAcquiredCondition;
use liberty_game::content::mission_scripts::MissionBase;
use liberty_game::content::mission_scripts::MissionDistanceNag;
use liberty_game::content::mission_scripts::MissionResponseCondition;
use liberty_game::content::mission_scripts::MissionState;
use liberty_game::content::mission_scripts::MissionTrigger;
use liberty_game::content::mission_scripts::MissionTriggerState;
use liberty_game::content::mission_scripts::NpcSystemEnterCondition;
use liberty_game::content::mission_scripts::NpcSystemExitCondition;
use liberty_game::content::mission_scripts::PlayerLaunchCondition;
use liberty_game::content::mission_scripts::PlayerManeuverCondition;
use liberty_game::content::mission_scripts::PopUpDialogCondition;
use liberty_game::content::mission_scripts::ProjectileHitCondition;
use liberty_game::content::mission_scripts::ProjectileHitShipToLabelCondition;
use liberty_game::content::mission_scripts::RelocateShipAction;
use liberty_game::content::mission_scripts::RumorHeardCondition;
use liberty_game::content::mission_scripts::SendCommAction;
use liberty_game::content::mission_scripts::SetNeuroNetObjectiveAction;
use liberty_game::content::mission_scripts::SpaceEnterCondition;
use liberty_game::content::mission_scripts::SpaceExitCondition;
use liberty_game::content::mission_scripts::SystemEnterCondition;
use liberty_game::content::mission_scripts::SystemExitCondition;
use liberty_game::content::mission_scripts::TetherBrokeCondition;
use liberty_game::content::mission_scripts::TimerCondition;
use liberty_game::content::mission_scripts::TradelaneEnteredCondition;
use liberty_game::content::mission_scripts::TradelaneExitedCondition;
use liberty_game::content::mission_scripts::TriggerAction;
use liberty_game::content::mission_scripts::TriggerCondition;
use liberty_game::content::mission_scripts::TrueCondition;
use liberty_game::content::mission_scripts::WatchTriggerCondition;
use liberty_game::content::mission_scripts::WatchVibeCondition;
use liberty_game::content::missions::Mission01a;
use liberty_game::content::missions::Mission01b;
use liberty_game::content::missions::Mission02;
use liberty_game::content::missions::Mission03;
use liberty_game::content::missions::Mission04;
use liberty_game::content::missions::Mission05;
use liberty_game::content::missions::Mission06;
use liberty_game::content::missions::Mission07;
use liberty_game::content::missions::Mission08;
use liberty_game::content::missions::Mission09;
use liberty_game::content::missions::Mission10;
use liberty_game::content::missions::Mission11;
use liberty_game::content::missions::Mission12;
use liberty_game::content::missions::Mission13;
use liberty_game::content::players::ContentPlayer;
use liberty_game::server::Controllers;
use liberty_game::server::MissionMessageType;
use liberty_game::server::bases::Gameflow;
use liberty_game::server::space::SpaceObjects;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::collections::HashMap;
use std::collections::HashSet;
use std::rc::Rc;

struct StoryHome {
    base: &'static str,
    dock: &'static str,
}

struct Story {
    name: &'static str,
    new_game: bool,
    end: StoryState,
    lines: &'static [&'static [&'static str]],
    formations: &'static [(StringId, &'static str)],
    shops: &'static [Shop],
    home: Option<StoryHome>,
    branch: Option<&'static str>,
    hunt: Option<&'static str>,
    spare: Option<&'static str>,
}

impl Story {
    const SAVED: Story = Story {
        name: "",
        new_game: false,
        end: StoryState::End,
        lines: &[],
        formations: &[],
        shops: &[],
        home: None,
        branch: None,
        hunt: None,
        spare: None,
    };
    const MANHATTAN: Option<StoryHome> = Some(StoryHome {
        base: "Li01_01_Base",
        dock: "Dock_Ring_Li01_01",
    });
    const MISSION1_BRANCH: Option<&str> = Some("Li01_Trade_Lane_Ring_34");
    const MISSION1_BOUNTY: Option<&str> = Some("d_mostwave2");
    const MISSION1: Story = Story {
        new_game: true,
        end: StoryState::Freetime0102,
        formations: &[
            (StringId(21845), "transport1"),
            (StringId(21850), "transport1"),
            (StringId(21890), "transport1"),
        ],
        shops: &[
            Shop {
                base: "Li01_01_Base",
                state: StoryState::Mission01aAccepted,
                trades: &[
                    Trade::sell_mounted("HpWeapon02"),
                    Trade::sell_cargo("ge_s_battery_01"),
                    Trade::sell_cargo("ge_s_repair_01"),
                    Trade::buy_mounted("li_gun01_mark02", "HpWeapon02"),
                    Trade::buy_mounted("li_gun01_mark02", "HpWeapon03"),
                    Trade::buy_cargo("commodity_water", 8),
                ],
            },
            Shop {
                base: "Li01_02_Base",
                state: StoryState::Mission01bAccepted,
                trades: &[
                    Trade::sell_commodities(),
                    Trade::sell_mounted("HpWeapon01"),
                    Trade::buy_mounted("co_gun01_mark02", "HpWeapon01"),
                ],
            },
        ],
        home: Self::MANHATTAN,
        ..Self::SAVED
    };
}

static STORIES: [Story; 16] = [
    Story {
        name: "m01a",
        lines: &[&["DX_M01_0640_KING", "DX_M01_0640B_KING"]],
        ..Story::MISSION1
    },
    Story {
        name: "m01b",
        lines: &[
            &["DX_M01_0630_KING"],
            &["DX_M01_0690_KING", "DX_M01_0690C_KING"],
        ],
        branch: Story::MISSION1_BRANCH,
        spare: Story::MISSION1_BOUNTY,
        ..Story::MISSION1
    },
    Story {
        name: "m01c",
        lines: &[&["DX_M01_0630_KING"], &["DX_M01_0690B_KING"]],
        branch: Story::MISSION1_BRANCH,
        hunt: Story::MISSION1_BOUNTY,
        ..Story::MISSION1
    },
    Story {
        name: "m01d",
        new_game: false,
        lines: &[&["DX_M01_0640_KING", "DX_M01_0640B_KING"]],
        ..Story::MISSION1
    },
    Story {
        name: "m02",
        end: StoryState::Freetime0203,
        home: Story::MANHATTAN,
        ..Story::SAVED
    },
    Story {
        name: "m03",
        end: StoryState::Freetime0304,
        ..Story::SAVED
    },
    Story {
        name: "m04",
        end: StoryState::Freetime0405,
        ..Story::SAVED
    },
    Story {
        name: "m05",
        end: StoryState::Freetime0506,
        ..Story::SAVED
    },
    Story {
        name: "m06",
        end: StoryState::Freetime0607,
        formations: &[(StringId(23142), "quint")],
        ..Story::SAVED
    },
    Story {
        name: "m07",
        end: StoryState::Freetime0708,
        ..Story::SAVED
    },
    Story {
        name: "m08",
        end: StoryState::Freetime0809,
        ..Story::SAVED
    },
    Story {
        name: "m09",
        end: StoryState::Freetime0910,
        ..Story::SAVED
    },
    Story {
        name: "m10",
        end: StoryState::Freetime1011,
        ..Story::SAVED
    },
    Story {
        name: "m11",
        end: StoryState::Freetime1112,
        ..Story::SAVED
    },
    Story {
        name: "m12",
        end: StoryState::Freetime1213,
        ..Story::SAVED
    },
    Story {
        name: "m13",
        end: StoryState::End,
        ..Story::SAVED
    },
];

type MissionOf = fn(&Rc<dyn ContentObject>) -> Option<Rc<dyn MissionBase>>;

type PathNode = (i32, i32, i32);

struct StoryRun {
    story: &'static Story,
    state: StoryState,
    objective: String,
    last_status: u64,
    progress_time: u64,
    results: usize,
    heard: HashSet<u32>,
    clicked: HashSet<u32>,
    visited: HashSet<RoomId>,
    launching: bool,
    accepted: bool,
    was_docked: bool,
    settled: u64,
    homeward: bool,
    home_distance: f32,
    through_gate: bool,
    travel: Vec3,
    nag: Option<Rc<MissionDistanceNag>>,
    spot: Option<Vec3>,
    spot_target: ObjectId,
    spot_health: f32,
    spot_time: u64,
    path: Option<Vec<Vec3>>,
    path_goal: Vec3,
    path_time: u64,
    race_ring: Option<Rc<DistanceCircleCondition>>,
    shop: StoryShop,
    shopped: HashSet<&'static str>,
    place: Vec3,
    last_scan: u64,
    reached: ObjectId,
    note: String,
    formation_leader: ObjectId,
    formation_time: u64,
    lane_time: Option<u64>,
    drift_time: Option<u64>,
    relocating: Vec<Rc<MissionTrigger>>,
    relocation: Option<(Vec3, u64)>,
}

pub struct StoryRoute;

impl StoryRoute {
    pub const ROUTE: TestRoute = TestRoute::new("story", || Box::pin(Self::run()));
    async fn run() {
        let name = TestDriver::variable("LIBERTY_TEST_STORY").unwrap_or_default();
        let Some(story) = STORIES
            .iter()
            .find(|story| eq_ignore_case(story.name, &name))
        else {
            TestDriver::finish(false, Some(&format!("no story case named \"{name}\"")));
            return;
        };
        Autopilot::protect();
        if story.new_game {
            Intro::choose_new_game(IntroState::NewGame);
            TestDriver::report("new game");
        } else if TestDriver::load_save() {
            TestDriver::report("save loaded");
        }
        let mut run = StoryRun::new(story);
        RouteSteps::every(|| run.update()).await;
    }
}

impl StoryRun {
    const ENGAGE_RANGE: f32 = 5000.0;
    const SCAN_RANGE: f32 = 1500.0;
    const BRANCH_RANGE: f32 = 12000.0;
    const LEASH_RANGE: f32 = 3000.0;
    const PLACE_RANGE: f32 = 500.0;
    const ARRIVE_RANGE: f32 = 100.0;
    const CLOSE_RANGE: f32 = 100.0;
    const NEAR_RANGE: f32 = 10000.0;
    const WANTED_RANGE: f32 = 30000.0;
    const CLOSE_GAP: f32 = 300.0;
    const FIRE_GAP: f32 = 500.0;
    const LOOT_RANGE: f32 = 3000.0;
    const HUNT_RANGE: f32 = 7000.0;
    const HOME_RANGE: f32 = 5000.0;
    const RING_RANGE: f32 = 10000.0;
    const HOME_PROGRESS: f32 = 1000.0;
    const NAG_LEASH: f32 = 1000.0;
    const TRAVEL_RANGE: f32 = 10000.0;
    const BOUNDARY_SHARE: f32 = 0.9;
    const ENCLOSURE_RADIUS: f32 = 1000.0;
    const PATH_STEP: f32 = 150.0;
    const SHIP_MARGIN: f32 = 25.0;
    const PATH_BUDGET: i32 = 1500;
    const SPOT_PATIENCE: u64 = 10000;
    const PATH_PATIENCE: u64 = 20000;
    const PATH_RETRY: u64 = 2000;
    const STATUS_INTERVAL: u64 = 10000;
    const STUCK_TIME: u64 = 300000;
    const SETTLE_TIME: u64 = 5000;
    const SCAN_INTERVAL: u64 = 5000;
    const SHOP_TIME: u64 = 1000;
    const FORMATION_SETTLE_TIME: u64 = 60000;
    const SLOT_DRIFT: f32 = 50.0;
    const FORMATION_PATIENCE: u64 = 10000;
    const RELOCATE_TIME: u64 = 1000;
    const RELOCATE_RANGE: f32 = 500.0;
    const MISSIONS: [MissionOf; 15] = [
        Self::mission_of::<Mission01a>,
        Self::mission_of::<Mission01b>,
        Self::mission_of::<Mission02>,
        Self::mission_of::<Mission03>,
        Self::mission_of::<Mission04>,
        Self::mission_of::<Mission05>,
        Self::mission_of::<Mission06>,
        Self::mission_of::<Mission07>,
        Self::mission_of::<Mission08>,
        Self::mission_of::<Mission09>,
        Self::mission_of::<Mission10>,
        Self::mission_of::<Mission11>,
        Self::mission_of::<Mission12>,
        Self::mission_of::<Mission13>,
        Self::mission_of::<GenericMission>,
    ];
    const CONDITIONS: [fn(&dyn Any) -> Option<&'static str>; 44] = [
        Self::condition_name::<BaseEnterCondition>,
        Self::condition_name::<BaseExitCondition>,
        Self::condition_name::<CargoScannedCondition>,
        Self::condition_name::<CharacterSelectCondition>,
        Self::condition_name::<CommCompleteCondition>,
        Self::condition_name::<CompareToPlaneCondition>,
        Self::condition_name::<CutsceneDoneCondition>,
        Self::condition_name::<DestroyedCondition>,
        Self::condition_name::<DistanceCircleCondition>,
        Self::condition_name::<DistanceToPositionCondition>,
        Self::condition_name::<DistanceToPositionLabelCondition>,
        Self::condition_name::<DistanceToShipCondition>,
        Self::condition_name::<EncounterLaunchedCondition>,
        Self::condition_name::<HasMissionCondition>,
        Self::condition_name::<HealthDecreasedCondition>,
        Self::condition_name::<InSpaceCondition>,
        Self::condition_name::<InTradelaneCondition>,
        Self::condition_name::<InZoneCondition>,
        Self::condition_name::<JumpInCompleteCondition>,
        Self::condition_name::<JumpgateActivatedCondition>,
        Self::condition_name::<LaunchCompleteCondition>,
        Self::condition_name::<LocationEnterCondition>,
        Self::condition_name::<LocationExitCondition>,
        Self::condition_name::<LootAcquiredCondition>,
        Self::condition_name::<MissionResponseCondition>,
        Self::condition_name::<NpcSystemEnterCondition>,
        Self::condition_name::<NpcSystemExitCondition>,
        Self::condition_name::<PlayerLaunchCondition>,
        Self::condition_name::<PlayerManeuverCondition>,
        Self::condition_name::<PopUpDialogCondition>,
        Self::condition_name::<ProjectileHitCondition>,
        Self::condition_name::<ProjectileHitShipToLabelCondition>,
        Self::condition_name::<RumorHeardCondition>,
        Self::condition_name::<SpaceEnterCondition>,
        Self::condition_name::<SpaceExitCondition>,
        Self::condition_name::<SystemEnterCondition>,
        Self::condition_name::<SystemExitCondition>,
        Self::condition_name::<TetherBrokeCondition>,
        Self::condition_name::<TimerCondition>,
        Self::condition_name::<TradelaneEnteredCondition>,
        Self::condition_name::<TradelaneExitedCondition>,
        Self::condition_name::<TrueCondition>,
        Self::condition_name::<WatchTriggerCondition>,
        Self::condition_name::<WatchVibeCondition>,
    ];
    fn new(story: &'static Story) -> Self {
        Self {
            story,
            state: StoryState(-1),
            objective: String::new(),
            last_status: 0,
            progress_time: Autopilot::game_now(),
            results: 0,
            heard: HashSet::new(),
            clicked: HashSet::new(),
            visited: HashSet::new(),
            launching: false,
            accepted: false,
            was_docked: false,
            settled: 0,
            homeward: false,
            home_distance: f32::MAX,
            through_gate: false,
            travel: Vec3::default(),
            nag: None,
            spot: None,
            spot_target: ObjectId::none(),
            spot_health: 0.0,
            spot_time: 0,
            path: None,
            path_goal: Vec3::default(),
            path_time: 0,
            race_ring: None,
            shop: StoryShop::default(),
            shopped: HashSet::new(),
            place: Vec3::default(),
            last_scan: 0,
            reached: ObjectId::none(),
            note: String::new(),
            formation_leader: ObjectId::none(),
            formation_time: 0,
            lane_time: None,
            drift_time: None,
            relocating: Vec::new(),
            relocation: None,
        }
    }
    fn update(&mut self) {
        self.listen_to_comms();
        if self.check_state() || self.check_relocation() {
            return;
        }
        self.answer_dialogs();
        let now = Autopilot::game_now();
        if now.wrapping_sub(self.progress_time) > Self::STUCK_TIME {
            TestDriver::report(&format!("the mission waits for:{}", Self::waits()));
            TestDriver::finish(
                false,
                Some(&format!(
                    "no progress for {} game seconds (story state {}, objective \"{}\")",
                    Self::STUCK_TIME / 1000,
                    self.state,
                    self.objective
                )),
            );
            return;
        }
        if Player::is_docked() {
            if !self.was_docked {
                self.was_docked = true;
                TestDriver::report(&format!(
                    "docked at base 0x{:08x}",
                    Player::get_base().value
                ));
            }
            self.in_base();
            return;
        }
        self.was_docked = false;
        self.launching = false;
        if TestDriver::in_control_in_space() {
            if !self.keeps_formation(now) {
                return;
            }
            self.in_space();
        } else if now.wrapping_sub(self.last_status) >= Self::STATUS_INTERVAL {
            self.last_status = now;
            Self::report_no_control();
        }
    }
    fn player_relocation(trigger: &Rc<MissionTrigger>) -> Option<Vec3> {
        trigger.actions.borrow().iter().find_map(|action| {
            (&**action as &dyn Any)
                .downcast_ref::<RelocateShipAction>()
                .filter(|relocate| eq_ignore_case(&relocate.ship.borrow(), "Player"))
                .map(|relocate| relocate.transform.get().translation)
        })
    }
    fn check_relocation(&mut self) -> bool {
        let now = Autopilot::game_now();
        if let Some(place) = self
            .relocating
            .iter()
            .filter(|trigger| trigger.state.get() == MissionTriggerState::Complete)
            .find_map(Self::player_relocation)
        {
            self.relocation = Some((place, now));
        }
        self.relocating = Self::active_triggers()
            .into_iter()
            .filter(|trigger| Self::player_relocation(trigger).is_some())
            .collect();
        let Some((place, time)) = self.relocation else {
            return false;
        };
        if now.wrapping_sub(time) < Self::RELOCATE_TIME || Space::get_player().is_none() {
            return false;
        }
        self.relocation = None;
        let distance = (Self::position() - place).length();
        if distance > Self::RELOCATE_RANGE {
            TestDriver::finish(
                false,
                Some(&format!(
                    "the mission moved the player's ship to {place}, but it is {distance:.0} m from there"
                )),
            );
            return true;
        }
        TestDriver::report(&format!(
            "the mission moved the player's ship to {place}; it is {distance:.0} m from there"
        ));
        false
    }
    fn truth(value: bool) -> &'static str {
        if value { "True" } else { "False" }
    }
    fn report_no_control() {
        let ship = Autopilot::find_player_ship();
        let exclusion = ship.as_ref().map_or(String::new(), |ship| {
            let exclusion = ship.equipped_object_base().control_exclusion.get();
            let [behavior, scripted, player, any] = [exclusion.behavior(), exclusion.scripted(), exclusion.player(), exclusion.any()].map(Self::truth);
            format!("ControlExclusion {{ Behavior = {behavior}, Scripted = {scripted}, Player = {player}, Any = {any} }}")
        });
        let behavior = ship
            .and_then(|ship| ship.get_behavior_interface())
            .map_or(String::new(), |manager| {
                manager.current_behavior.get().to_string()
            });
        let [space, loading, letterbox] = [
            TestDriver::in_environment(&Space::get_environment()),
            Space::is_loading(),
            Letterbox::is_on(),
        ]
        .map(Self::truth);
        TestDriver::report(&format!(
            "in space without control: space {space}, loading {loading}, letterbox {letterbox}, exclusion {exclusion}, behavior {behavior}"
        ));
    }
    fn check_state(&mut self) -> bool {
        let state = ContentPlayer::find(Player::client_id())
            .map_or(StoryState(-1), |player| player.story_state.get());
        if state != self.state {
            self.state = state;
            self.progress();
            TestDriver::report(&format!("story state {state}"));
        }
        for (result, text) in TestDriver::mission_results().into_iter().skip(self.results) {
            self.results += 1;
            TestDriver::report(&format!("mission message {result:?} \"{text}\""));
            if matches!(
                result,
                MissionMessageType::Failed | MissionMessageType::Failure
            ) {
                TestDriver::report(&format!("the mission waited for:{}", Self::waits()));
                TestDriver::finish(
                    false,
                    Some(&format!(
                        "the mission failed: \"{text}\" (story state {state}, objective \"{}\")",
                        self.objective
                    )),
                );
                return true;
            }
        }
        if state < self.story.end {
            return false;
        }
        if let Some(missing) = self.story.lines.iter().find(|lines| !self.heard_any(lines)) {
            TestDriver::finish(
                false,
                Some(&format!(
                    "the story reached {state} without any of the lines {}",
                    missing.join(", ")
                )),
            );
            return true;
        }
        let Some(home) = &self.story.home else {
            TestDriver::report(&format!("the story reached {state}"));
            TestDriver::finish(true, None);
            return true;
        };
        if Player::is_docked()
            && Player::get_base() == BaseId::from_nickname(Some(home.base))
            && TestDriver::idle_in_base()
        {
            TestDriver::report(&format!("docked at {}", home.base));
            TestDriver::finish(true, None);
            return true;
        }
        if !self.homeward {
            self.homeward = true;
            self.progress();
            TestDriver::report(&format!("the missions are over; going to {}", home.base));
        }
        false
    }
    fn listen_to_comms(&mut self) {
        let inbox = RadioInbox::player();
        for message in inbox.messages.iter().take(inbox.count.get() as usize) {
            for &line in message
                .lines
                .borrow()
                .iter()
                .take(message.line_count.get() as usize)
            {
                if !self.heard.insert(line) {
                    continue;
                }
                self.progress();
                for heard in self.story.lines.iter().filter_map(|lines| {
                    lines
                        .iter()
                        .find(|name| NicknameId::create(Some(name)) == line)
                }) {
                    TestDriver::report(&format!("heard {heard}"));
                }
            }
        }
    }
    fn answer_dialogs(&mut self) {
        let popup = NeuroNetMissionMessage::with_static_open_window(|open| open.borrow().clone())
            .filter(|window| window.mode.get() == MissionMessageMode::Popup);
        if let Some(popup) = popup {
            let answer = popup
                .ok_button
                .borrow()
                .clone()
                .or_else(|| popup.yes_button.borrow().clone())
                .map(|button| button as Rc<dyn WindowControl>);
            let button = answer.or_else(|| {
                popup
                    .close_button
                    .borrow()
                    .clone()
                    .map(|button| button as Rc<dyn WindowControl>)
            });
            TestDriver::report("closing a popup");
            if let Some(button) = button {
                popup.handle_message(ControlNotification::Clicked, Some(&button), 0);
            }
            self.progress();
        }
        for sequence in ScriptSequenceController::instance().sequences.values() {
            let offer = sequence
                .offer_dialog
                .borrow()
                .as_ref()
                .and_then(|dialog| dialog.callback.borrow().clone());
            if let Some(offer) = offer.filter(|_| !sequence.offer_dialog_answered.get()) {
                TestDriver::report("accepting the offer");
                offer(OfferAnswer::Accepted);
                self.accepted = true;
                self.progress();
                return;
            }
            let information = sequence
                .information_dialog
                .borrow()
                .as_ref()
                .and_then(|dialog| dialog.callback.borrow().clone());
            if let Some(information) =
                information.filter(|_| !sequence.information_dialog_closed.get())
            {
                TestDriver::report("closing the information");
                information(OfferAnswer::Accepted);
                self.progress();
                return;
            }
        }
    }
    fn report_room(room: RoomId) {
        let mut sequences = Vec::new();
        for sequence in ScriptSequenceController::instance().sequences.values() {
            let [started, ended, letterbox] = [
                sequence.started.get(),
                sequence.ended.get(),
                sequence.uses_letterbox.get(),
            ]
            .map(Self::truth);
            sequences.push(format!(
                "sequence 0x{:08x} started {started} ended {ended} letterbox {letterbox}",
                sequence.rtc.get()
            ));
        }
        let [idle, dialog] = [
            TestDriver::idle_in_base(),
            WindowManager::neuro_net_dialog_open(),
        ]
        .map(Self::truth);
        TestDriver::report(&format!(
            "in room 0x{:08x}: idle {idle}, dialog {dialog}, {} objective(s), letterbox {:.2}/{:.2}, {}",
            room.value,
            Player::get_objective_count(),
            Letterbox::amount(),
            Letterbox::target(),
            sequences.join(", ")
        ));
    }
    fn in_base(&mut self) {
        let controller = LocationController::instance();
        let now = Autopilot::game_now();
        let current = controller.current_room.get();
        if now.wrapping_sub(self.last_status) >= Self::STATUS_INTERVAL {
            self.last_status = now;
            Self::report_room(current);
        }
        if !self.launching && TestDriver::in_environment(&MissionBriefing::get()) {
            self.launching = true;
            self.accepted = false;
            TestDriver::set_briefing_continued(false);
            TestDriver::enter_fly(
                TestDriverFlyStep::FlyLaunching,
                "the mission sends the player to space",
            );
        }
        if self.launching {
            TestDriver::launch_and_fly();
            return;
        }
        if !TestDriver::idle_in_base()
            || WindowManager::neuro_net_dialog_open()
            || now < self.settled
        {
            return;
        }
        if current == RoomId::none() || !controller.is_room_loaded(current) {
            return;
        }
        let Some(room) = controller.get_current_room() else {
            return;
        };
        self.visited.insert(current);
        if !self.accepted
            && let Some((wanted, character)) = self.wanted(&room)
        {
            if wanted != current {
                TestDriver::report(&format!(
                    "going to room 0x{:08x}, where the mission waits",
                    wanted.value
                ));
                self.visited.insert(wanted);
                controller.go_to_location_later(wanted, 0.0, true);
            } else if let Some(character) = character {
                self.clicked.insert(character.properties.get_key());
                TestDriver::report(&format!(
                    "talking to character {}",
                    character.properties.individual_name.get().0
                ));
                character.on_hotspot_click();
                self.progress();
            }
            self.settled = now + Self::SETTLE_TIME;
            return;
        }
        if Player::ship_archetype() == ArchetypeId::none() {
            return;
        }
        let open = self.story.shops.iter().find(|shop| {
            shop.state == self.state
                && BaseId::from_nickname(Some(shop.base)) == Player::get_base()
                && !self.shopped.contains(shop.base)
        });
        if let Some(open) = open {
            if self.shop.run(open) {
                self.shopped.insert(open.base);
            }
            self.settled = now + Self::SHOP_TIME;
            return;
        }
        if Player::get_objective_count() > 0
            || self.homeward
            || Self::awaited::<LaunchCompleteCondition>(|_| true).is_some()
            || Self::awaited::<SpaceEnterCondition>(|_| true).is_some()
            || Self::awaited::<BaseExitCondition>(|_| true).is_some()
            || Self::awaited::<InSpaceCondition>(|space| space.in_space.get()).is_some()
        {
            TestDriver::report("launching");
            self.launching = true;
            self.accepted = false;
            TestDriver::set_fly_step(TestDriverFlyStep::FlyToBase);
            TestDriver::launch_and_fly();
        }
    }
    fn wanted(&self, room: &Rc<RoomObject>) -> Option<(RoomId, Option<Rc<CharacterObject>>)> {
        let base = ContentPlayer::find(Player::client_id())?.get_base()?;
        let base_id = base.base_2;
        let here = room.room.get();
        if let Some(select) =
            Self::awaited::<CharacterSelectCondition>(|select| select.base_2.get() == base_id)
        {
            let location = select.location.get();
            let character = base
                .find_room(location)
                .filter(|_| location == here)
                .and_then(|info| {
                    let mut wanted = None;
                    info.find_character(&select.fixture.borrow(), Player::client_id(), &mut wanted);
                    room.find_character(wanted?.handle.get())
                });
            if location != here
                || character.as_ref().is_some_and(|character| {
                    !self.clicked.contains(&character.properties.get_key())
                })
            {
                return Some((location, character));
            }
        }
        let rtcs = Self::running_mission().map_or(Vec::new(), |mission| {
            mission.mission_base_base().rtcs.borrow().clone()
        });
        for rtc in rtcs {
            let Some(scene) = rtc
                .info
                .borrow()
                .clone()
                .filter(|scene| scene.base_2.get() == base_id)
            else {
                continue;
            };
            if scene.location.get() != here {
                return Some((scene.location.get(), None));
            }
            if let Some(character) = self.scene_character(room, scene.rtc.get()) {
                return Some((here, Some(character)));
            }
        }
        if let Some(enter) = Self::awaited::<LocationEnterCondition>(|enter| {
            enter.base_2.get() == base_id && !self.visited.contains(&enter.location.get())
        }) {
            return Some((enter.location.get(), None));
        }
        Self::awaited::<LocationEnterCondition>(|enter| {
            enter.base_2.get() == base_id && enter.location.get() == here
        })?;
        let rooms = LocationController::instance()
            .get_base_data(Player::get_base())?
            .get_const_room_data_list();
        rooms
            .iter()
            .map(|other| other.room_id.get())
            .find(|other| *other != here && !self.visited.contains(other))
            .map(|other| (other, None))
    }
    fn scene_character(&self, room: &Rc<RoomObject>, rtc: u32) -> Option<Rc<CharacterObject>> {
        let behaviors = LocationController::instance().get_script_behaviors(room.room.get())?;
        let characters = room.characters.borrow().clone();
        characters.into_iter().flatten().find(|character| {
            let behavior = character.properties.behavior.get();
            behavior != -1
                && !self.clicked.contains(&character.properties.get_key())
                && behaviors
                    .find(behavior as u32)
                    .is_some_and(|behavior| behavior.rtc.get() == rtc)
        })
    }
    fn position() -> Vec3 {
        Autopilot::player_object().get_position()
    }
    fn distance(object: &Rc<dyn ClientGameObject>) -> f32 {
        (object.get_position() - Self::position()).length()
    }
    fn player_id() -> ObjectId {
        Autopilot::player_object().get_id()
    }
    fn standing(object: &Rc<dyn ClientGameObject>) -> Standing {
        NeuroNet::get_standing(Space::get_player().as_ref(), Some(object))
    }
    fn find_solar(nickname: Option<&str>) -> Option<Rc<dyn ClientGameObject>> {
        ObjectDatabase::find_by_id(ObjectId::from_nickname(Some(nickname?)), ObjectKind::Solar)
    }
    fn dock_target(object: &Rc<dyn ClientGameObject>) -> BaseId {
        Autopilot::solar_of(object).map_or(BaseId::none(), |solar| {
            solar.equipped_object_base().dock_target.get()
        })
    }
    fn docks_through_gate() -> bool {
        let target = Autopilot::manager(&Autopilot::player_ship())
            .dock()
            .target
            .get()
            .and_then(|target| target.get_common_object());
        Autopilot::in_gate()
            || Solar::cast_game_object_2(target.as_ref()).is_some_and(|gate| {
                matches!(
                    gate.get_object_type(),
                    ObjectType::TradelaneRing | ObjectType::JumpGate | ObjectType::JumpHole
                )
            })
    }
    fn in_space(&mut self) {
        Autopilot::protect();
        if !matches!(
            Autopilot::player_behavior(),
            BehaviorType::FreeFlight | BehaviorType::Face
        ) {
            PlayerControls::set_throttle(1.0);
        }
        let objective_index = Autopilot::active_objective();
        let objective = objective_index.and_then(Player::get_objective);
        self.report_status(objective.as_ref());

        if Autopilot::player_behavior() == BehaviorType::Dock {
            let given = Autopilot::manager(&Autopilot::player_ship())
                .dock()
                .target
                .get()
                .map(|given| given.get_id());
            if let Some(given) = given.filter(|&given| given != Autopilot::target_id()) {
                self.note(format!(
                    "the game docks the player with 0x{:08x}",
                    given.value
                ));
                return;
            }
            if Self::docks_through_gate() {
                self.through_gate = true;
                return;
            }
        }
        if self.through_gate || Autopilot::in_gate() {
            self.through_gate = false;
            Autopilot::set_routed(false);
        }
        Autopilot::set_in_gate(false);
        if self.homeward {
            self.go_home(self.story.home.as_ref().expect("The story has no home."));
            return;
        }

        let player_id = Self::player_id();
        let scan =
            Self::awaited::<CargoScannedCondition>(|scan| scan.scanner_id.get() == player_id);
        if let Some(scanned) = scan
            .and_then(|scan| ObjectDatabase::find_by_id(scan.scanned_id.get(), ObjectKind::Ship))
        {
            self.scan(&scanned);
            return;
        }
        if !self.refuses()
            && let Some(leader) = self.formation_leader(objective.as_ref())
        {
            self.note(format!(
                "the mission wants the player in formation with ship 0x{:08x}",
                leader.get_id().value
            ));
            Autopilot::order(
                leader.get_id(),
                UserCommand::ManeuverFormation,
                BehaviorType::Formation,
            );
            return;
        }
        if let Some((ring, counts)) = Self::race_ring() {
            if counts {
                self.note(format!("racing through {}", ring.circle.borrow()));
                self.race_through(ring);
            } else {
                self.note(format!(
                    "waiting for the race to start before {}",
                    ring.circle.borrow()
                ));
                Self::hold();
            }
            return;
        }
        if let Some((boundary, center)) = Self::boundary() {
            self.note(format!(
                "keeping inside the mission's {:.0} m of {}",
                boundary.distance_squared.get().sqrt(),
                boundary.other_object.borrow()
            ));
            Autopilot::fly_straight(center.get_position());
            return;
        }
        let mut target = objective
            .as_ref()
            .and_then(|objective| objective.get_object());
        if target.is_none()
            && let Some(nag) = self.nagging()
        {
            let place = nag.target_position.get();
            self.note(format!(
                "the mission nags the player back within {:.0} m of {:.0}, {:.0}",
                nag.distance.get(),
                place.x,
                place.z
            ));
            self.goto_place(place, None);
            return;
        }
        let mut place = Vec3::default();
        let mut system = SystemId::none();
        let placed = objective
            .as_ref()
            .is_some_and(|objective| objective.get_location(&mut place, &mut system));
        if placed && target.is_none() {
            HudContactList::show_objective(objective_index.unwrap_or_default());
            target = HudWaypoint::current()
                .and_then(|waypoint| waypoint.get_object())
                .filter(Self::actionable);
        }
        let leash = if placed { None } else { Self::leash() };
        if !placed && let Some(installation) = self.wanted_destroyed(ObjectKind::Solar) {
            self.note(format!(
                "destroying installation 0x{:08x}, which the mission waits for",
                installation.get_id().value
            ));
            self.destroy(&installation);
            return;
        }
        if let Some(hunted) = self.hunted() {
            if let Some(lane) = Self::find_solar(self.story.branch)
                .filter(|lane| Self::distance(lane) > Self::LEASH_RANGE)
            {
                self.note(format!(
                    "too far from {} while hunting; going back",
                    self.story.branch.unwrap_or_default()
                ));
                self.goto_object(&lane);
                return;
            }
            self.note(format!(
                "hunting ship 0x{:08x} for {}",
                hunted.get_id().value,
                self.story.hunt.unwrap_or_default()
            ));
            Self::fight(&hunted);
            return;
        }
        if let Some(ring) = target.as_ref().filter(|target| {
            Self::is_lane_ring(target)
                && (Self::lane_awaited(target) || Self::near_awaited(target).is_some())
        }) {
            self.note(format!(
                "docking with lane ring 0x{:08x}, which the mission waits for",
                ring.get_id().value
            ));
            Autopilot::dock_at_gate(ring);
            return;
        }
        let region = objective
            .as_ref()
            .filter(|_| target.as_ref().is_none_or(Autopilot::is_gate))
            .and_then(|_| {
                Self::awaited_region(|center, reach| {
                    target.as_ref().is_none_or(|target| {
                        (center - target.get_position()).length() < Self::RING_RANGE / 5.0
                            && reach > Self::PLACE_RANGE * Self::PLACE_RANGE
                    }) && (center - Self::position()).length() < Self::NEAR_RANGE
                        && (center - Self::position()).length_squared() > reach
                        && (target.is_some()
                            || !placed
                            || (place - center).length_squared() > reach)
                })
            });
        let direct = target.as_ref().is_some_and(Self::is_direct)
            || placed && target.is_none()
            || region.is_some();
        if !direct && let Some(quarry) = self.marked_hostile() {
            Self::fight(&quarry);
            return;
        }
        if !direct && let Some(enemy) = self.nearest_hostile(leash.as_ref()) {
            if let Some(leash) = leash
                .as_ref()
                .filter(|leash| Self::distance(leash) > Self::LEASH_RANGE)
            {
                self.note(format!(
                    "too far from ship 0x{:08x} in a fight; going back",
                    leash.get_id().value
                ));
                Autopilot::order(
                    leash.get_id(),
                    UserCommand::ManeuverGoto,
                    BehaviorType::Goto,
                );
                return;
            }
            Self::fight(&enemy);
            return;
        }
        TestDriver::set_gun_aim(None);
        if let Some(loot) = Self::mission_loot() {
            self.note(format!(
                "tractoring the mission's loot 0x{:08x}",
                loot.get_id().value
            ));
            Autopilot::tractor(&loot);
            return;
        }
        let away = |place: Vec3| (place - Self::position()).length();
        let journey = Self::destination(objective.as_ref()).filter(|&(goal, goal_system)| {
            goal_system != Player::system()
                || Self::running_mission()
                    .is_some_and(|mission| mission.mission_base_base().nav_path.active.get())
                    && away(goal) > Self::TRAVEL_RANGE
                    && (!placed
                        || away(place) > Self::TRAVEL_RANGE
                        || target.as_ref().is_some_and(|target| {
                            Self::is_lane_ring(target) && !Self::lane_awaited(target)
                        }))
        });
        if let Some((goal, goal_system)) = journey {
            if (goal - self.travel).length() > Self::ARRIVE_RANGE {
                self.travel = goal;
                Autopilot::set_routed(false);
            }
            self.note(format!(
                "travelling by the best path to {:.0}, {:.0} in system 0x{:08x}",
                goal.x, goal.z, goal_system.value
            ));
            Autopilot::fly_to(ObjectId::none(), goal, goal_system);
            return;
        }
        if target.is_none()
            && !placed
            && let Some(solar) = Self::awaited_base(|base| Player::get_base_solar(base).is_some())
                .and_then(Player::get_base_solar)
        {
            let dock = Self::dock_of(&solar.require_client_game_object());
            self.note(format!(
                "docking with 0x{:08x}, whose base the mission waits for",
                dock.get_id().value
            ));
            self.dock_through(&dock);
            return;
        }
        if let Some((center, reach)) = region {
            self.note(format!(
                "the mission waits for the player near {:.0}, {:.0}, {:.0}",
                center.x, center.y, center.z
            ));
            let inward = Self::position() - center;
            self.goto_place(
                center + inward * ((reach / inward.length_squared()).sqrt() / 2.0),
                None,
            );
            return;
        }
        if objective.is_some() && target.is_none() && !placed {
            let meet = Self::awaited::<DistanceToShipCondition>(|distance| {
                distance.inside.get()
                    && distance.object_id.get() == player_id
                    && ObjectDatabase::find_by_id(distance.other_object_id.get(), ObjectKind::Any)
                        .is_some_and(|near| Self::distance(&near) < Self::NEAR_RANGE)
            });
            if let Some(meet) = meet
                && let Some(other) =
                    ObjectDatabase::find_by_id(meet.other_object_id.get(), ObjectKind::Any)
            {
                self.note(format!(
                    "the mission waits for the player near {}",
                    meet.other_object.borrow()
                ));
                self.goto_object(&other);
                return;
            }
            target = Self::marked();
        }
        match target.filter(|target| target.get_id() != player_id) {
            Some(target) => self.go_to_target(&target),
            None => self.go_to_waypoint(
                (placed && system == Player::system()).then_some(place),
                leash.as_ref(),
            ),
        }
    }
    fn is_direct(target: &Rc<dyn ClientGameObject>) -> bool {
        let gate = Autopilot::is_gate(target);
        gate && !Self::is_lane_ring(target)
            || Self::dock_target(target).is_valid() && Self::dock_awaited(target)
            || Self::standing(target) == Standing::Hostile
                && (Autopilot::ship_of(target).is_some()
                    || Autopilot::solar_of(target).is_some() && !gate)
            || Self::near_awaited(target).is_some_and(|close| Self::distance(target) > close)
    }
    fn go_to_waypoint(&mut self, place: Option<Vec3>, leash: Option<&Rc<dyn ClientGameObject>>) {
        if let Some(place) = place {
            let Some(portal) = Self::portal_at(place) else {
                self.goto_place(place, None);
                return;
            };
            self.note(format!(
                "docking with 0x{:08x} at the waypoint",
                portal.get_id().value
            ));
            if Self::enclosed(portal.get_position()) {
                self.dock_through(&portal);
            } else {
                Autopilot::dock_at_gate(&portal);
            }
        } else if let Some(leash) = leash.filter(|leash| Self::distance(leash) > Self::LEASH_RANGE)
        {
            self.note(format!(
                "nothing to do; staying with ship 0x{:08x}",
                leash.get_id().value
            ));
            self.goto_object(leash);
        } else {
            Self::hold();
        }
    }
    fn go_to_target(&mut self, target: &Rc<dyn ClientGameObject>) {
        let id = target.get_id().value;
        let hostile = Self::standing(target) == Standing::Hostile;
        if Self::is_loot(target) {
            Autopilot::tractor(target);
        } else if Autopilot::is_gate(target) {
            let lane = Self::is_lane_ring(target);
            if let Some(near) =
                Self::near_awaited(target).filter(|&near| !lane && Self::distance(target) > near)
            {
                self.note(format!(
                    "the mission waits for the player within {near:.0} m of 0x{id:08x}"
                ));
                self.goto_object(target);
            } else if lane && !Self::lane_awaited(target) {
                self.note(format!("lane ring 0x{id:08x} is only a waypoint"));
                self.goto_object(target);
            } else {
                Autopilot::dock_at_gate(target);
            }
        } else if hostile
            && Autopilot::solar_of(target).is_some()
            && !(Self::dock_target(target).is_valid() && Self::dock_awaited(target))
        {
            self.note(format!("destroying hostile objective 0x{id:08x}"));
            self.destroy(target);
        } else if Autopilot::ship_of(target).is_some() {
            if hostile {
                Self::fight(target);
            } else if let Some(lane) =
                Self::find_solar(self.story.branch).filter(|_| self.refuses())
            {
                self.note(format!(
                    "staying out of formation near {}",
                    self.story.branch.unwrap_or_default()
                ));
                if Self::distance(&lane) > Self::LEASH_RANGE {
                    self.goto_object(&lane);
                } else {
                    Self::hold();
                }
            } else {
                self.goto_object(target);
            }
        } else if Self::dock_target(target).is_valid()
            || Self::object_type(target) == Some(ObjectType::Planet)
        {
            let dock = Self::dock_of(target);
            let docking = Autopilot::player_behavior() == BehaviorType::Dock
                && Autopilot::target_id() == dock.get_id();
            if docking || Self::dock_awaited(&dock) {
                self.note(format!("docking with 0x{:08x}", dock.get_id().value));
                self.dock_through(&dock);
            } else {
                self.note(format!(
                    "waiting at 0x{:08x} until the mission says to dock",
                    dock.get_id().value
                ));
                self.goto_object(&dock);
            }
        } else {
            self.goto_object(target);
        }
    }
    fn keeps_formation(&mut self, now: u64) -> bool {
        let player = Autopilot::player_object();
        let mut leader: Option<Rc<dyn SpaceObject>> = None;
        player.get_formation_leader(&mut leader);
        let named = Self::running_mission().is_some_and(|mission| {
            leader.as_ref().is_some_and(|leader| {
                self.story
                    .formations
                    .iter()
                    .any(|(_, name)| mission.find_ship_id(name) == leader.get_id())
            })
        });
        let formed = named && Autopilot::player_behavior() == BehaviorType::Formation;
        if formed
            && let Some(leader) = &leader
            && leader.get_id() != self.formation_leader
        {
            self.formation_leader = leader.get_id();
            self.formation_time = now;
        }
        let Some(leader) = ObjectDatabase::find_by_id(self.formation_leader, ObjectKind::Ship)
        else {
            self.formation_leader = ObjectId::none();
            return true;
        };
        let [mut leader_lane, mut player_lane] = [false; 2];
        leader.is_using_tradelane(&mut leader_lane);
        player.is_using_tradelane(&mut player_lane);
        if leader_lane && !player_lane {
            let since = *self.lane_time.get_or_insert(now);
            if now.wrapping_sub(since) > Self::FORMATION_PATIENCE {
                TestDriver::finish(
                    false,
                    Some(&format!(
                        "formation leader 0x{:08x} entered a trade lane without the player",
                        self.formation_leader.value
                    )),
                );
                return false;
            }
            return true;
        }
        self.lane_time = None;
        if !formed {
            self.formation_leader = ObjectId::none();
            self.drift_time = None;
            return true;
        }
        if leader_lane || now.wrapping_sub(self.formation_time) < Self::FORMATION_SETTLE_TIME {
            self.drift_time = None;
            return true;
        }
        let leader: Rc<dyn SpaceObject> = leader;
        let mut offset = Vec3::ZERO;
        player.get_formation_offset(&mut offset);
        let slot = TurnHelper::get_center(Some(&leader)) + leader.get_orientation() * offset;
        let heading = TurnHelper::get_heading(Some(&leader));
        let error = TurnHelper::get_center(Some(&(player.clone() as Rc<dyn SpaceObject>))) - slot;
        let drift = (error - heading * error.dot(heading)).length();
        if drift <= Self::SLOT_DRIFT {
            self.drift_time = None;
            return true;
        }
        let since = *self.drift_time.get_or_insert(now);
        if now.wrapping_sub(since) > Self::FORMATION_PATIENCE {
            TestDriver::finish(
                false,
                Some(&format!(
                    "the player is {drift:.0} m beside its slot in the formation of 0x{:08x} (offset {offset:.0?})",
                    self.formation_leader.value
                )),
            );
            return false;
        }
        true
    }
    fn formation_leader(
        &self,
        objective: Option<&Rc<MissionObjective>>,
    ) -> Option<Rc<dyn ClientGameObject>> {
        let named = objective.and_then(|objective| {
            self.story
                .formations
                .iter()
                .find(|(text, _)| *text == objective.text.string_id.get())
        });
        if let Some((_, named)) = named
            && let Some(mission) = Self::running_mission()
        {
            return ObjectDatabase::find_by_id(mission.find_ship_id(named), ObjectKind::Ship);
        }
        let formation = Self::awaited::<PlayerManeuverCondition>(|maneuver| {
            maneuver.maneuver.get() == BehaviorType::Formation && !maneuver.inverse.get()
        });
        if let Some(formation) = formation {
            return ObjectDatabase::find_by_id(formation.target_id.get(), ObjectKind::Ship);
        }
        let player_id = Self::player_id();
        let close = Self::awaited::<DistanceToShipCondition>(|distance| {
            !distance.inside.get()
                && distance.object_id.get() == player_id
                && distance.distance_squared.get() <= Self::CLOSE_RANGE * Self::CLOSE_RANGE
        })?;
        ObjectDatabase::find_by_id(close.other_object_id.get(), ObjectKind::Ship)
    }
    fn running_mission() -> Option<Rc<dyn MissionBase>> {
        let instance = Controllers::find_controller(ContentModule::current().story_mission())?
            .instance
            .borrow()
            .clone()?;
        Self::MISSIONS.iter().find_map(|cast| cast(&instance))
    }
    fn mission_of<T: MissionBase>(object: &Rc<dyn ContentObject>) -> Option<Rc<dyn MissionBase>> {
        (object.clone() as Rc<dyn Any>)
            .downcast::<T>()
            .ok()
            .map(|mission| mission as Rc<dyn MissionBase>)
    }
    fn mission_loot() -> Option<Rc<dyn ClientGameObject>> {
        let mission = Self::running_mission()?;
        Autopilot::nearest(ObjectKind::Loot, Self::LOOT_RANGE, |object| {
            mission.find_loot(object.get_id()).is_some()
        })
    }
    fn go_home(&mut self, home: &StoryHome) {
        let dock = ObjectId::from_nickname(Some(home.dock));
        let Some(solar) = ObjectDatabase::find_by_id(dock, ObjectKind::Solar) else {
            TestDriver::finish(false, Some(&format!("{} is not in this system", home.dock)));
            return;
        };
        let distance = Self::distance(&solar);
        if distance < self.home_distance - Self::HOME_PROGRESS {
            self.home_distance = distance;
            self.progress();
        }
        if Autopilot::player_behavior() == BehaviorType::Dock && Autopilot::target_id() == dock {
            return;
        }
        if distance < Self::HOME_RANGE {
            self.note(format!("docking with {}", home.dock));
            Autopilot::dock_at(dock, Some(&solar));
        } else {
            self.note(format!("flying to {} by the best path", home.dock));
            if Autopilot::fly_to(dock, solar.get_position(), Player::system()) {
                Autopilot::dock_at(dock, Some(&solar));
            }
        }
    }
    fn destination(objective: Option<&Rc<MissionObjective>>) -> Option<(Vec3, SystemId)> {
        let system_of = |base: BaseId| Universe::get_base(base).map(|base| base.get_system());
        let wanted = match objective {
            Some(objective) => Autopilot::objective_base(objective),
            None => Self::awaited_base(|base| {
                system_of(base).is_some_and(|system| system != Player::system())
            }),
        };
        if let Some(goal) = wanted
            && let Some(system) = system_of(goal)
        {
            let mut place = Vec3::default();
            Gameflow::get_base_position(system, goal, &mut place);
            return Some((place, system));
        }
        let mission = Self::running_mission()?;
        let path = &mission.mission_base_base().nav_path;
        (path.active.get() && path.target_system.get().is_valid())
            .then(|| (path.target_position.get(), path.target_system.get()))
    }
    fn boundary() -> Option<(Rc<DistanceToShipCondition>, Rc<dyn ClientGameObject>)> {
        let player_id = Self::player_id();
        Self::active_triggers().iter().find_map(|trigger| {
            let distance = Self::condition::<DistanceToShipCondition>(trigger)?;
            let reach = distance.distance_squared.get();
            if distance.inside.get()
                || distance.object_id.get() != player_id
                || reach <= 0.0
                || !Self::has_action::<ChangeStateAction>(trigger, |change| {
                    change.state.get() == MissionState::Failed
                })
            {
                return None;
            }
            let other =
                ObjectDatabase::find_by_id(distance.other_object_id.get(), ObjectKind::Any)?;
            let far = (other.get_position() - Self::position()).length_squared()
                > reach * Self::BOUNDARY_SHARE * Self::BOUNDARY_SHARE;
            far.then_some((distance, other))
        })
    }
    fn nagging(&mut self) -> Option<Rc<MissionDistanceNag>> {
        let mission = Self::running_mission()?;
        let nags: Vec<Rc<MissionDistanceNag>> = mission
            .mission_base_base()
            .nags
            .objects
            .borrow()
            .values()
            .filter_map(|nag| (nag.clone() as Rc<dyn Any>).downcast().ok())
            .collect();
        let away =
            |nag: &MissionDistanceNag| (nag.target_position.get() - Self::position()).length();
        let kept = self.nag.take().filter(|kept| {
            nags.iter().any(|nag| Rc::ptr_eq(nag, kept)) && away(kept) > kept.distance.get() / 2.0
        });
        self.nag = kept.or_else(|| {
            nags.into_iter().rfind(|nag| {
                nag.is_timer_running.get()
                    && nag.distance.get() >= Self::NAG_LEASH
                    && away(nag) > nag.distance.get()
            })
        });
        self.nag.clone()
    }
    fn waits() -> String {
        if Self::running_mission().is_none() {
            return "no mission".to_string();
        }
        let side = |inside: bool| if inside { "inside" } else { "outside" };
        let mut waits = String::new();
        for trigger in Self::active_triggers() {
            if let Some(at) = Self::condition::<DistanceToPositionCondition>(&trigger) {
                let place = at.position.get();
                waits += &format!(
                    " near({} {} {:.0} of {:.0},{:.0}, tick {:?}, {:.0}/{:.0} s)",
                    at.object.borrow(),
                    side(at.inside.get()),
                    at.distance_squared.get().sqrt(),
                    place.x,
                    place.z,
                    at.tick.get(),
                    at.time_left.get(),
                    at.duration.get()
                );
            } else if let Some(ship) = Self::condition::<DistanceToShipCondition>(&trigger) {
                waits += &format!(
                    " near({} {} {:.0} of {})",
                    ship.object.borrow(),
                    side(ship.inside.get()),
                    ship.distance_squared.get().sqrt(),
                    ship.other_object.borrow()
                );
            } else if let Some(condition) = trigger.condition.borrow().as_ref() {
                let name = Self::CONDITIONS
                    .iter()
                    .find_map(|name| name(&**condition))
                    .unwrap_or_default();
                waits += &format!(" {}", name.replace("Condition", ""));
            }
        }
        waits
    }
    fn condition_name<T: TriggerCondition>(condition: &dyn Any) -> Option<&'static str> {
        condition.is::<T>().then(|| {
            std::any::type_name::<T>()
                .rsplit("::")
                .next()
                .unwrap_or_default()
        })
    }
    fn active_triggers() -> Vec<Rc<MissionTrigger>> {
        let triggers = Self::running_mission().map_or(Vec::new(), |mission| {
            mission.mission_base_base().active_triggers.values()
        });
        triggers
            .into_iter()
            .map(|(_, trigger)| trigger)
            .filter(|trigger| trigger.state.get() == MissionTriggerState::Active)
            .collect()
    }
    fn condition<T: TriggerCondition>(trigger: &Rc<MissionTrigger>) -> Option<Rc<T>> {
        (trigger.condition.borrow().clone()? as Rc<dyn Any>)
            .downcast()
            .ok()
    }
    fn has_action<T: TriggerAction>(
        trigger: &Rc<MissionTrigger>,
        wanted: impl Fn(&T) -> bool,
    ) -> bool {
        trigger.actions.borrow().iter().any(|action| {
            (&**action as &dyn Any)
                .downcast_ref::<T>()
                .is_some_and(&wanted)
        })
    }
    fn awaited<T: TriggerCondition>(wanted: impl Fn(&T) -> bool) -> Option<Rc<T>> {
        Self::active_triggers()
            .iter()
            .filter_map(Self::condition::<T>)
            .find(|condition| wanted(condition))
    }
    fn note(&mut self, text: String) {
        if text != self.note {
            TestDriver::report(&text);
            self.note = text;
        }
    }
    fn scan(&mut self, ship: &Rc<dyn ClientGameObject>) {
        let id = ship.get_id();
        Self::hold();
        if Self::distance(ship) > Self::SCAN_RANGE {
            self.note(format!(
                "waiting for ship 0x{:08x} to come within scanning range",
                id.value
            ));
            return;
        }
        let now = Autopilot::game_now();
        if now.wrapping_sub(self.last_scan) < Self::SCAN_INTERVAL {
            return;
        }
        self.last_scan = now;
        TestDriver::report(&format!("scanning the cargo of ship 0x{:08x}", id.value));
        if let Some(scanner) = WindowManager::find(Some("NN_Scanner")) {
            scanner.handle_command(WindowCommand::Hide, None, 0);
        }
        Hud::target_object(id, 0);
        KeyMap::send_event(UserCommand::ScanCargo, false);
    }
    fn goto_object(&mut self, target: &Rc<dyn ClientGameObject>) {
        let id = target.get_id();
        let gap = Self::distance(target)
            - Autopilot::common_object(target).map_or(0.0, |object| object.get_radius());
        let arrived =
            Autopilot::target_id() == id && Autopilot::player_behavior() != BehaviorType::Goto;
        if gap < Self::ARRIVE_RANGE || gap < Self::PLACE_RANGE && (arrived || self.reached == id) {
            self.reached = id;
            Self::hold();
            return;
        }
        PlayerControls::set_throttle(1.0);
        Autopilot::order(id, UserCommand::ManeuverGoto, BehaviorType::Goto);
    }
    fn object_type(object: &Rc<dyn ClientGameObject>) -> Option<ObjectType> {
        Autopilot::solar_of(object).map(|solar| solar.get_object_type())
    }
    fn dock_of(solar: &Rc<dyn ClientGameObject>) -> Rc<dyn ClientGameObject> {
        let ring = if Self::object_type(solar) == Some(ObjectType::Planet) {
            Self::ring_of(solar)
        } else {
            None
        };
        ring.unwrap_or_else(|| solar.clone())
    }
    fn ring_of(planet: &Rc<dyn ClientGameObject>) -> Option<Rc<dyn ClientGameObject>> {
        Autopilot::nearest(ObjectKind::Solar, f32::MAX, |object| {
            Self::object_type(object) == Some(ObjectType::DockingRing)
                && (object.get_position() - planet.get_position()).length() < Self::RING_RANGE
        })
    }
    fn is_loot(object: &Rc<dyn ClientGameObject>) -> bool {
        Loot::cast_game_object(Autopilot::common_object(object).as_ref()).is_some()
    }
    fn actionable(marker: &Rc<dyn ClientGameObject>) -> bool {
        Autopilot::is_gate(marker)
            || Autopilot::ship_of(marker).is_some()
            || Self::is_loot(marker)
            || Self::dock_target(marker).is_valid()
    }
    fn hold() {
        if matches!(
            Autopilot::player_behavior(),
            BehaviorType::FreeFlight | BehaviorType::Goto
        ) {
            PlayerControls::set_cruise(false);
            PlayerControls::set_throttle(0.0);
        }
    }
    fn near_awaited(object: &Rc<dyn ClientGameObject>) -> Option<f32> {
        let (player_id, id) = (Self::player_id(), object.get_id());
        Self::awaited::<DistanceToShipCondition>(|distance| {
            distance.inside.get()
                && distance.object_id.get() == player_id
                && distance.other_object_id.get() == id
        })
        .map(|near| near.distance_squared.get().sqrt())
    }
    fn race_through(&mut self, ring: Rc<DistanceCircleCondition>) {
        let ship = Autopilot::player_ship();
        Autopilot::set_target_id(ObjectId::none());
        if Autopilot::behavior(&ship) != BehaviorType::FreeFlight {
            Autopilot::manager(&ship).set_behavior(BehaviorType::FreeFlight, true, None);
        }
        if !ship.is_cruise_active() {
            PlayerControls::set_throttle(1.0);
            PlayerControls::set_cruise(true);
            return;
        }
        let velocity = ship.get_velocity();
        if self
            .race_ring
            .as_ref()
            .is_some_and(|last| Rc::ptr_eq(last, &ring))
            || velocity.length() < CombatRoute::CRUISE_SPEED
        {
            return;
        }
        let (mut center, mut orientation) = (Vec3::default(), Mat3::default());
        SpaceObjects::get_location_orientation(ring.circle_id.get(), &mut center, &mut orientation);
        let normal = ring.normal.get();
        ship.beam_object(
            ring.center.get() - normal * Self::ARRIVE_RANGE,
            orientation,
            false,
        );
        let ship: Rc<dyn GameObject> = ship;
        PhysicsSystem::add_to_velocity(&ship, normal * velocity.length() - velocity);
        self.race_ring = Some(ring);
    }
    fn race_ring() -> Option<(Rc<DistanceCircleCondition>, bool)> {
        let mut found = None;
        for trigger in Self::active_triggers() {
            let Some(ring) = Self::condition::<DistanceCircleCondition>(&trigger)
                .filter(|ring| eq_ignore_case(&ring.object.borrow(), "Player"))
            else {
                continue;
            };
            if Self::has_action::<SetNeuroNetObjectiveAction>(&trigger, |_| true) {
                return Some((ring, true));
            }
            if !matches!(found, Some((_, true))) {
                found = Some((
                    ring,
                    !Self::has_action::<SendCommAction>(&trigger, |_| true),
                ));
            }
        }
        found
    }
    fn awaited_region(wanted: impl Fn(Vec3, f32) -> bool) -> Option<(Vec3, f32)> {
        let player_id = Self::player_id();
        let near = Self::awaited::<DistanceToPositionCondition>(|distance| {
            distance.inside.get()
                && distance.object_id.get() == player_id
                && wanted(distance.position.get(), distance.distance_squared.get())
        });
        if let Some(near) = near {
            return Some((near.position.get(), near.distance_squared.get()));
        }
        let mission = Self::running_mission()?;
        Self::awaited::<DistanceToPositionLabelCondition>(|distance| {
            distance.inside.get()
                && distance.any_ship.get()
                && mission.has_label(player_id, distance.label.get().id)
                && wanted(distance.position.get(), distance.distance_squared.get())
        })
        .map(|labelled| (labelled.position.get(), labelled.distance_squared.get()))
    }
    fn awaited_base(wanted: impl Fn(BaseId) -> bool) -> Option<BaseId> {
        Self::awaited::<BaseEnterCondition>(|enter| wanted(enter.base_2.get()))
            .map(|enter| enter.base_2.get())
            .or_else(|| {
                Self::awaited::<LocationEnterCondition>(|enter| wanted(enter.base_2.get()))
                    .map(|enter| enter.base_2.get())
            })
    }
    fn dock_awaited(dock: &Rc<dyn ClientGameObject>) -> bool {
        let base = Self::dock_target(dock);
        let id = dock.get_id();
        base != BaseId::none()
            && (Self::awaited_base(|awaited| awaited == base).is_some()
                || Self::awaited::<SpaceExitCondition>(|_| true).is_some())
            || Self::awaited::<PlayerManeuverCondition>(|maneuver| {
                let target = maneuver.target.borrow();
                maneuver.maneuver.get() == BehaviorType::Dock
                    && !maneuver.inverse.get()
                    && (target.is_empty()
                        || maneuver.target_id.get() == id
                        || ObjectId::from_nickname(Some(&target)) == id)
            })
            .is_some()
    }
    fn lane_awaited(ring: &Rc<dyn ClientGameObject>) -> bool {
        let (player_id, id) = (Self::player_id(), ring.get_id());
        Self::awaited::<TradelaneEnteredCondition>(|lane| {
            lane.ship_id.get() == player_id
                && (lane.ring_id.get() == id || lane.other_ring_id.get() == id)
        })
        .is_some()
    }
    fn portal_at(place: Vec3) -> Option<Rc<dyn ClientGameObject>> {
        Autopilot::objects(ObjectKind::Solar)
            .into_iter()
            .find(|object| {
                Autopilot::is_gate(object)
                    && !Self::is_lane_ring(object)
                    && (object.get_position() - place).length() < Self::PLACE_RANGE
            })
    }
    fn is_lane_ring(object: &Rc<dyn ClientGameObject>) -> bool {
        Self::object_type(object) == Some(ObjectType::TradelaneRing)
    }
    fn dock_through(&mut self, dock: &Rc<dyn ClientGameObject>) {
        if Self::object_type(dock) == Some(ObjectType::AirlockGate)
            && Self::enclosed(dock.get_position())
            && Autopilot::player_behavior() != BehaviorType::Dock
            && Self::distance(dock) > Self::PLACE_RANGE
        {
            self.goto_place(dock.get_position(), Some(dock));
            return;
        }
        Autopilot::dock_at(dock.get_id(), Some(dock));
    }
    fn goto_place(&mut self, place: Vec3, goal: Option<&Rc<dyn ClientGameObject>>) {
        let from = Self::position();
        let distance = (place - from).length();
        let same = (place - self.place).length() < Self::ARRIVE_RANGE;
        if distance < Self::ARRIVE_RANGE
            || same
                && distance < Self::PLACE_RANGE
                && Autopilot::player_behavior() != BehaviorType::Goto
        {
            Self::hold();
            return;
        }
        self.place = place;
        if (Self::enclosed(from) || Self::enclosed(place))
            && !Self::clear(from, place, goal)
            && let Some(via) = self.via(place, goal)
        {
            Autopilot::fly_straight(via);
            return;
        }
        Autopilot::goto_position(place, Self::ARRIVE_RANGE);
    }
    fn enclosed(point: Vec3) -> bool {
        Autopilot::objects(ObjectKind::Solar).iter().any(|object| {
            let radius = Autopilot::common_object(object).map_or(0.0, |object| object.get_radius());
            radius > Self::ENCLOSURE_RADIUS && (object.get_position() - point).length() < radius
        })
    }
    fn struck(from: Vec3, to: Vec3) -> Vec<(Rc<dyn GameObject>, Vec3)> {
        let hits: [Rc<PhysicsSystemRayHit>; 16] =
            std::array::from_fn(|_| PhysicsSystemRayHit::new());
        let count = PhysicsSystem::find_ray_collisions(Player::system(), from, to, &hits);
        let player = Autopilot::common_object(&Autopilot::player_object());
        hits.iter()
            .take(count.max(0) as usize)
            .filter_map(|hit| Some((hit.object.borrow().clone()?, hit.position.get())))
            .filter(|(object, _)| !CollisionLog::same(player.as_ref(), object))
            .collect()
    }
    fn clear_line(from: Vec3, to: Vec3, goal: Option<&Rc<dyn GameObject>>) -> bool {
        Self::struck(from, to).iter().all(|(object, _)| {
            CollisionLog::same(goal, object)
                || matches!(
                    object.game_object_base().object_class,
                    GameObjectClass::Ship | GameObjectClass::Object
                )
        })
    }
    fn clear(from: Vec3, to: Vec3, goal: Option<&Rc<dyn ClientGameObject>>) -> bool {
        let goal = goal.and_then(Autopilot::common_object);
        let along = to - from;
        let axis = if along.y.abs() < 0.9 * along.length() {
            Vec3::new(0.0, 1.0, 0.0)
        } else {
            Vec3::new(1.0, 0.0, 0.0)
        };
        let mut side = Vec3::cross(along, axis);
        side = side * (Self::SHIP_MARGIN / side.length().max(0.001));
        let up = Vec3::cross(along, side) * (1.0 / along.length().max(0.001));
        [Vec3::default(), side, side * -1.0, up, up * -1.0]
            .iter()
            .all(|&offset| Self::clear_line(from + offset, to + offset, goal.as_ref()))
    }
    fn via(&mut self, place: Vec3, goal: Option<&Rc<dyn ClientGameObject>>) -> Option<Vec3> {
        let from = Self::position();
        let now = Autopilot::game_now();
        let patience = if self.path.is_none() {
            Self::PATH_RETRY
        } else {
            Self::PATH_PATIENCE
        };
        if (self.path_goal - place).length() > Self::ARRIVE_RANGE
            || now.wrapping_sub(self.path_time) > patience
        {
            self.path = Self::find_path(from, place, goal);
            self.path_goal = place;
            self.path_time = now;
            self.note(match &self.path {
                None => "no path round the structure".to_string(),
                Some(path) => format!("steering round the structure by {} points", path.len()),
            });
        }
        let path = self.path.as_mut()?;
        while path.len() > 1
            && ((path[0] - from).length() < Self::ARRIVE_RANGE
                || Self::clear_line(from, path[1], None))
        {
            path.remove(0);
        }
        path.first().copied()
    }
    fn find_path(
        from: Vec3,
        place: Vec3,
        goal: Option<&Rc<dyn ClientGameObject>>,
    ) -> Option<Vec<Vec3>> {
        let point = |node: PathNode| {
            from + Vec3::new(node.0 as f32, node.1 as f32, node.2 as f32) * Self::PATH_STEP
        };
        let mut open = PathQueue::default();
        let mut costs = HashMap::from([((0, 0, 0), 0.0)]);
        let mut previous: HashMap<PathNode, PathNode> = HashMap::new();
        open.enqueue((0, 0, 0), (place - from).length());
        for _ in 0..Self::PATH_BUDGET {
            let node = open.dequeue()?;
            let at = point(node);
            if Self::clear(at, place, goal) {
                let mut path = vec![place];
                let mut step = node;
                while let Some(&before) = previous.get(&step) {
                    path.insert(0, point(step));
                    step = before;
                }
                return Some(path);
            }
            for (x, y, z) in Self::directions() {
                let next = (node.0 + x, node.1 + y, node.2 + z);
                let to = point(next);
                let cost = costs[&node] + (to - at).length();
                if costs.get(&next).is_some_and(|&known| known <= cost)
                    || !Self::clear(at, to, None)
                {
                    continue;
                }
                costs.insert(next, cost);
                previous.insert(next, node);
                open.enqueue(next, cost + (place - to).length());
            }
        }
        None
    }
    fn directions() -> impl Iterator<Item = PathNode> {
        (-1..=1)
            .flat_map(|x| (-1..=1).flat_map(move |y| (-1..=1).map(move |z| (x, y, z))))
            .filter(|&direction| direction != (0, 0, 0))
    }
    fn marked() -> Option<Rc<dyn ClientGameObject>> {
        [ObjectKind::Loot, ObjectKind::Ship, ObjectKind::Solar]
            .into_iter()
            .find_map(|kind| Autopilot::nearest(kind, f32::MAX, Autopilot::listed))
    }
    fn refuses(&self) -> bool {
        if self.story.branch.is_none()
            || self
                .story
                .lines
                .first()
                .is_some_and(|lines| self.heard_any(lines))
        {
            return false;
        }
        Self::find_solar(self.story.branch)
            .is_some_and(|branch| Self::distance(&branch) < Self::BRANCH_RANGE)
    }
    fn heard_any(&self, lines: &[&str]) -> bool {
        lines
            .iter()
            .any(|line| self.heard.contains(&NicknameId::create(Some(line))))
    }
    fn marked_hostile(&self) -> Option<Rc<dyn ClientGameObject>> {
        Autopilot::nearest(ObjectKind::Ship, Self::ENGAGE_RANGE, |object| {
            Autopilot::listed(object) && self.attackable(object, false)
        })
    }
    fn attackable(&self, object: &Rc<dyn ClientGameObject>, awaited: bool) -> bool {
        let standing = Self::standing(object);
        if standing != Standing::Hostile && (!awaited || standing == Standing::Friendly)
            || self
                .story
                .spare
                .is_some_and(|spare| Self::labelled(spare, object))
        {
            return false;
        }
        match Autopilot::ship_of(object) {
            Some(ship) => ship.get_hit_points() > 0.0,
            None => Autopilot::solar_of(object).is_some_and(|solar| solar.get_hit_points() > 0.0),
        }
    }
    fn labelled(trigger: &str, object: &Rc<dyn ClientGameObject>) -> bool {
        let Some(mission) = Self::running_mission() else {
            return false;
        };
        let found = mission
            .mission_base_base()
            .triggers
            .borrow()
            .get(&NicknameId::create(Some(trigger)))
            .cloned();
        found
            .filter(|found| found.state.get() == MissionTriggerState::Active)
            .and_then(|found| Self::condition::<DestroyedCondition>(&found))
            .is_some_and(|destroyed| mission.has_label(object.get_id(), destroyed.label.get().id))
    }
    fn hunted(&self) -> Option<Rc<dyn ClientGameObject>> {
        let hunt = self.story.hunt?;
        let branch = Self::find_solar(self.story.branch);
        Autopilot::nearest(ObjectKind::Ship, f32::MAX, |object| {
            self.attackable(object, false)
                && Self::labelled(hunt, object)
                && branch.as_ref().is_none_or(|branch| {
                    (object.get_position() - branch.get_position()).length() < Self::HUNT_RANGE
                })
        })
    }
    fn wanted_destroyed(&self, kind: ObjectKind) -> Option<Rc<dyn ClientGameObject>> {
        let mission = Self::running_mission()?;
        let labels: Vec<u32> = Self::active_triggers()
            .iter()
            .filter_map(Self::condition::<DestroyedCondition>)
            .map(|destroyed| destroyed.label.get().id)
            .collect();
        if labels.is_empty() {
            return None;
        }
        Autopilot::nearest(kind, Self::WANTED_RANGE, |object| {
            Autopilot::listed(object)
                && self.attackable(object, true)
                && labels
                    .iter()
                    .any(|&label| mission.has_label(object.get_id(), label))
        })
    }
    fn destroy(&mut self, installation: &Rc<dyn ClientGameObject>) {
        let id = installation.get_id();
        let object =
            Autopilot::common_object(installation).expect("The installation has no common object.");
        let center = object.get_center_of_mass();
        let point = Autopilot::hull_point(installation, center).unwrap_or(center);
        let health = object
            .as_simple_object()
            .map_or(0.0, |object| object.get_hit_points());
        let position = Self::position();
        let now = Autopilot::game_now();
        if self.spot_target != id || health < self.spot_health {
            if self.spot_target != id {
                self.spot = None;
            }
            self.spot_target = id;
            self.spot_health = health;
            self.spot_time = now;
        } else if now.wrapping_sub(self.spot_time) > Self::SPOT_PATIENCE {
            self.note(format!(
                "no damage to 0x{:08x}; trying another firing spot",
                id.value
            ));
            self.spot = Self::firing_spot(installation, point, Some(position));
            self.spot_time = now;
        }
        let blocked = Self::blocked(installation, position, point);
        let away = self
            .spot
            .is_some_and(|spot| (spot - position).length() >= Self::PLACE_RANGE);
        let there = self.spot.is_some() && !away && !blocked;
        if blocked && self.spot.is_none() {
            self.spot = Self::firing_spot(installation, point, None);
        }
        if let Some(spot) = self.spot.filter(|_| away || blocked) {
            self.note(format!(
                "moving to a clear line of fire at 0x{:08x}",
                id.value
            ));
            Autopilot::goto_position(spot, Self::CLOSE_RANGE);
            return;
        }
        let toward = position - point;
        if !there
            && toward.length() > Self::FIRE_GAP * 2.0
            && Self::enclosed(position)
            && !Self::clear(position, point, Some(installation))
            && let Some(via) = self.via(
                point + toward * (Self::CLOSE_GAP / toward.length()),
                Some(installation),
            )
        {
            Autopilot::fly_straight(via);
            return;
        }
        let (gap, center, _) = Autopilot::approach(
            installation,
            if there {
                Self::FIRE_GAP
            } else {
                Self::CLOSE_GAP
            },
            0,
        );
        if gap < Self::FIRE_GAP {
            let ship = Autopilot::player_ship();
            Autopilot::shoot(&ship, center, -ship.get_velocity());
        }
    }
    fn blocked(target: &Rc<dyn ClientGameObject>, from: Vec3, point: Vec3) -> bool {
        let beyond = point + (point - from) * (10.0 / (point - from).length().max(1.0));
        let mut nearest = None;
        let mut best = f32::MAX;
        for (object, position) in Self::struck(from, beyond) {
            let distance = (position - from).length();
            if distance < best {
                best = distance;
                nearest = Some(object);
            }
        }
        nearest.is_some_and(|nearest| {
            !CollisionLog::same(Autopilot::common_object(target).as_ref(), &nearest)
        })
    }
    fn firing_spot(
        target: &Rc<dyn ClientGameObject>,
        point: Vec3,
        avoid: Option<Vec3>,
    ) -> Option<Vec3> {
        let from = Self::position();
        let mut best: Option<Vec3> = None;
        let mut reach = Self::CLOSE_GAP;
        while best.is_none() && reach <= Self::FIRE_GAP * 2.0 {
            for (x, y, z) in Self::directions() {
                let direction = Vec3::new(x as f32, y as f32, z as f32);
                let spot = point + direction * (1.0 / direction.length()) * reach;
                if !Self::blocked(target, spot, point)
                    && PhysicsSystem::find_sphere_collisions(
                        Player::system(),
                        spot,
                        Self::CLOSE_RANGE,
                        &mut [None],
                    ) == 0
                    && avoid.is_none_or(|avoid| (spot - avoid).length() > Self::CLOSE_GAP)
                    && best.is_none_or(|best| {
                        (spot - from).length_squared() < (best - from).length_squared()
                    })
                {
                    best = Some(spot);
                }
            }
            reach += Self::CLOSE_GAP;
        }
        best
    }
    fn leash() -> Option<Rc<dyn ClientGameObject>> {
        Autopilot::nearest(ObjectKind::Ship, f32::MAX, |object| {
            Autopilot::listed(object) && Self::standing(object) == Standing::Friendly
        })
    }
    fn nearest_hostile(
        &self,
        leash: Option<&Rc<dyn ClientGameObject>>,
    ) -> Option<Rc<dyn ClientGameObject>> {
        Autopilot::nearest(
            ObjectKind::Ship,
            if leash.is_none() {
                Self::ENGAGE_RANGE
            } else {
                f32::MAX
            },
            |object| {
                Autopilot::ship_of(object).is_some()
                    && self.attackable(object, false)
                    && leash.is_none_or(|leash| {
                        (object.get_position() - leash.get_position()).length() < Self::LEASH_RANGE
                    })
            },
        )
    }
    fn fight(enemy: &Rc<dyn ClientGameObject>) {
        let enemy_ship = Autopilot::ship_of(enemy).expect("The enemy is no ship.");
        let ship = Autopilot::player_ship();
        let away = enemy.get_position() - Self::position();
        let distance = away.length();
        if distance > Self::ENGAGE_RANGE
            || distance > Self::SCAN_RANGE
                && Vec3::dot(enemy_ship.get_velocity(), away)
                    > ship.get_velocity().length() * distance
        {
            Autopilot::order(
                enemy.get_id(),
                UserCommand::ManeuverGoto,
                BehaviorType::Goto,
            );
            return;
        }
        Autopilot::cruise_off(&ship);
        Autopilot::engage(enemy, &enemy_ship);
    }
    fn report_status(&mut self, objective: Option<&Rc<MissionObjective>>) {
        let mut text = String::new();
        if let Some(objective) = objective {
            objective.text.format(&mut text, 255);
        }
        let now = Autopilot::game_now();
        if text != self.objective {
            self.objective = text;
            self.progress();
        } else if now.wrapping_sub(self.last_status) < Self::STATUS_INTERVAL {
            return;
        }
        self.last_status = now;
        let position = Self::position();
        let mut place = Vec3::default();
        let place = match objective
            .filter(|objective| objective.get_location(&mut place, &mut SystemId::none()))
        {
            Some(_) => format!("{:.0} m", (place - position).length()),
            None => "no place".to_string(),
        };
        let targeted = ObjectDatabase::find_by_id(Autopilot::target_id(), ObjectKind::Any);
        let aim = targeted.and_then(|targeted| {
            let aimed = Autopilot::common_object(&targeted)?.as_simple_object()?;
            Some(format!(
                "; target 0x{:08x} {:.0} m, {:.0} hit points",
                Autopilot::target_id().value,
                Self::distance(&targeted),
                aimed.get_hit_points()
            ))
        });
        TestDriver::report(&format!(
            "objective {} \"{}\" ({place}); behavior {}, {:.0} m/s at {:.0}, {:.0}, {:.0}{}; {} s",
            objective.map_or(0, |objective| objective.text.string_id.get().0),
            self.objective,
            Autopilot::player_behavior(),
            Autopilot::player_ship().get_velocity().length(),
            position.x,
            position.y,
            position.z,
            aim.unwrap_or_default(),
            now / 1000
        ));
    }
    fn progress(&mut self) {
        self.progress_time = Autopilot::game_now();
        self.visited.clear();
    }
}

#[derive(Default)]
struct PathQueue {
    nodes: Vec<(PathNode, f32)>,
}

impl PathQueue {
    const CHILDREN: usize = 4;
    fn enqueue(&mut self, node: PathNode, cost: f32) {
        let mut index = self.nodes.len();
        self.nodes.push((node, cost));
        while index > 0 {
            let parent = (index - 1) / Self::CHILDREN;
            if cost >= self.nodes[parent].1 {
                break;
            }
            self.nodes.swap(index, parent);
            index = parent;
        }
    }
    fn dequeue(&mut self) -> Option<PathNode> {
        if self.nodes.is_empty() {
            return None;
        }
        let (node, _) = self.nodes.swap_remove(0);
        let mut index = 0;
        loop {
            let first = index * Self::CHILDREN + 1;
            let mut least = index;
            for child in first..(first + Self::CHILDREN).min(self.nodes.len()) {
                if self.nodes[child].1 < self.nodes[least].1 {
                    least = child;
                }
            }
            if least == index {
                return Some(node);
            }
            self.nodes.swap(index, least);
            index = least;
        }
    }
}
