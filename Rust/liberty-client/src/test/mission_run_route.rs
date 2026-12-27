use crate::ClientMain;
use crate::bases::LocationController;
use crate::common::FormattedStringExtensionsTrait;
use crate::flight::ClientGameObject;
use crate::flight::HudContactList;
use crate::flight::HudWaypoint;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::flight::Space;
use crate::flight::Standing;
use crate::interface::UserCommand;
use crate::interface::WindowManager;
use crate::screens::MissionObjective;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetMissionVendor;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::Destination;
use crate::test::DockingRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use glam::Vec3;
use liberty_files::ini::IniReader;
use liberty_game::TestCommand;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::GameObject;
use liberty_game::common::IdString;
use liberty_game::common::Loot;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::ai::BehaviorType;
use liberty_game::content::ContentData;
use liberty_game::content::CriticalLoot;
use liberty_game::content::MissionKind;
use liberty_game::server::MissionMessageType;
use liberty_platform::DotNetRandom;
use liberty_platform::clock;
use std::rc::Rc;

#[derive(Clone, Copy, PartialEq, Eq)]
enum MissionRunPhase {
    Arrive,
    Accept,
    Launch,
    Mission,
    Return,
}

struct MissionRun {
    phase: MissionRunPhase,
    phase_start: u64,
    home: Destination,
    offer_key: u32,
    kills: i32,
    last_status: u64,
    last_missile: u64,
    objective: String,
    dying: bool,
    died_at: u64,
    critical_loot: Vec<ArchetypeId>,
    loot_id: ObjectId,
}

pub struct MissionRunRoute;

impl MissionRunRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("mission-run", || Box::pin(Self::run()))
    };
    async fn run() {
        let Some(home) = Destination::try_read() else {
            TestDriver::finish(false, Some("the base is not set"));
            return;
        };
        if let Some(kind) = MissionRun::wanted_kind() {
            let seed = TestDriver::seed();
            TestDriver::command(TestCommand::ForceMission(kind, seed));
            TestDriver::report(&format!(
                "the job board offers a mission of type {kind}, seed {seed}"
            ));
        }
        let dying = TestDriver::variable("LIBERTY_TEST_DIE").is_some();
        if !dying {
            Autopilot::protect();
        }
        Autopilot::moved();
        let mut run = MissionRun {
            phase: MissionRunPhase::Arrive,
            phase_start: Autopilot::game_now(),
            home,
            offer_key: 0,
            kills: 0,
            last_status: 0,
            last_missile: 0,
            objective: String::new(),
            dying,
            died_at: 0,
            critical_loot: Vec::new(),
            loot_id: ObjectId::none(),
        };
        RouteSteps::every(|| run.update()).await;
    }
}

impl MissionRun {
    const ENGAGE_RANGE: f32 = 5000.0;
    const CLOSE_GAP: f32 = 300.0;
    const FIRE_GAP: f32 = 500.0;
    const MISSILE_GAP: f32 = 1000.0;
    const MISSILE_INTERVAL: u64 = 1000;
    const DESTROY_LOOT_TEXT: StringId = StringId(327754);
    const TRACTOR_LOOT_TEXT: StringId = StringId(327755);
    const RETURN_LOOT_TEXT: StringId = StringId(327756);
    const STATUS_INTERVAL: u64 = 10000;
    const ANSWER_TIME: u64 = 15000;
    const DEATH_VIEW_TIME: u64 = 3000;
    fn wanted_kind() -> Option<MissionKind> {
        TestDriver::variable("LIBERTY_TEST_MISSION_TYPE")?
            .parse::<i32>()
            .ok()
            .map(|number| MissionKind((number - 1) as u8))
    }
    fn update(&mut self) {
        let now = Autopilot::game_now();
        if self.dying && TestDriver::died() {
            if self.died_at == 0 {
                self.died_at = now;
                TestDriver::report("the ship is destroyed");
            } else if now.wrapping_sub(self.died_at) > Self::DEATH_VIEW_TIME {
                TestDriver::finish(true, None);
            }
            return;
        }
        match self.phase {
            MissionRunPhase::Arrive => {
                if DockingRoute::dock(self.home) {
                    TestDriver::report("docked at the base");
                    self.enter(MissionRunPhase::Accept);
                }
            }
            MissionRunPhase::Accept => self.accept(),
            MissionRunPhase::Launch => {
                if TestDriver::launch_and_fly() {
                    self.enter(MissionRunPhase::Mission);
                }
            }
            MissionRunPhase::Mission => self.fly_mission(),
            MissionRunPhase::Return => {
                if TestDriver::idle_in_base() {
                    TestDriver::finish(true, None);
                } else if TestDriver::in_control_in_space() {
                    Autopilot::protect();
                    if Autopilot::stuck() {
                        TestDriver::finish(
                            false,
                            Some("the ship has stopped moving on the way back"),
                        );
                        return;
                    }
                    self.report_status(None);
                    self.return_to_base();
                }
            }
        }
    }
    fn enter(&mut self, phase: MissionRunPhase) {
        self.phase = phase;
        self.phase_start = Autopilot::game_now();
        Autopilot::moved();
    }
    fn accept(&mut self) {
        let missions = TestDriver::idle_in_base()
            .then(|| LocationController::instance().get_missions(Player::get_base()));
        let late = Autopilot::game_now().wrapping_sub(self.phase_start) > Self::ANSWER_TIME;
        if self.offer_key != 0 {
            if missions.is_none_or(|missions| missions.find(self.offer_key).is_none())
                && Player::get_objective_count() > 0
            {
                TestDriver::report(&format!(
                    "the mission started, {} objective(s)",
                    Player::get_objective_count()
                ));
                self.enter(MissionRunPhase::Launch);
            } else if late {
                TestDriver::finish(false, Some("the accepted mission did not start"));
            }
            return;
        }

        let Some(missions) = missions.filter(|missions| missions.count() > 0) else {
            if late {
                let why = match TestDriver::variable("LIBERTY_TEST_MISSION_TYPE") {
                    Some(kind) => format!("no mission of type {kind} could be made at this base"),
                    None => format!(
                        "the job board has no missions (reason {})",
                        NeuroNetMissionVendor::empty_reason().0
                    ),
                };
                TestDriver::finish(false, Some(&why));
            }
            return;
        };
        let count = missions.count();
        let wanted_kind = Self::wanted_kind();
        let mut offered = String::new();
        let mut wanted = Vec::new();
        for index in 0..count {
            let kind = missions.require_record_at(index).mission_type.get();
            offered += &format!(" {kind}");
            if wanted_kind.is_none_or(|wanted| wanted == kind) {
                wanted.push(index);
            }
        }
        TestDriver::report(&format!("offered mission types:{offered}"));
        if wanted.is_empty() {
            TestDriver::finish(
                false,
                Some(&format!(
                    "no mission of type {} on the job board",
                    wanted_kind.unwrap_or_default()
                )),
            );
            return;
        }
        let index = TestDriver::variable("LIBERTY_TEST_MISSION")
            .and_then(|index| index.parse::<i32>().ok())
            .unwrap_or_else(|| {
                wanted[DotNetRandom::new(clock::tick_count() as i32).next_max(wanted.len() as i32)
                    as usize]
            });
        let mission = missions.require_record_at(index % count);
        self.offer_key = mission.get_key();
        self.phase_start = Autopilot::game_now();
        let offer = mission.offer_id.get();
        TestDriver::report(&format!(
            "{count} missions; accepting number {}, offer {offer} (type {}, {} credits)",
            index % count,
            mission.mission_type.get(),
            mission.reward.get()
        ));
        ClientMain::server().mission_response(
            offer,
            mission.response_type.get(),
            true,
            Player::client_id(),
        );
    }
    fn fly_mission(&mut self) {
        TestDriver::set_gun_aim(None);
        if let Some(result) = TestDriver::mission_result().filter(|_| !self.dying) {
            let outcome = if matches!(
                result,
                MissionMessageType::Succeeded | MissionMessageType::Success
            ) {
                "succeeded".to_string()
            } else {
                format!("failed (message kind {})", result as i32)
            };
            TestDriver::report(&format!(
                "mission {outcome} after {} kills; returning to the base",
                self.kills
            ));
            Autopilot::set_routed(false);
            self.enter(MissionRunPhase::Return);
            return;
        }
        if !TestDriver::in_control_in_space() {
            return;
        }
        if !self.dying {
            Autopilot::protect();
        } else if let Some(enemy) = Self::nearest_hostile(ObjectKind::Ship)
            .or_else(|| Self::nearest_hostile(ObjectKind::Solar))
        {
            self.report_status(None);
            Autopilot::cruise_off(&Autopilot::player_ship());
            if (enemy.get_position() - Autopilot::player_object().get_position()).length()
                > Autopilot::FIRE_RANGE
            {
                Autopilot::order(
                    enemy.get_id(),
                    UserCommand::ManeuverGoto,
                    BehaviorType::Goto,
                );
            } else {
                PlayerControls::set_throttle(0.0);
            }
            return;
        }
        if Autopilot::stuck() {
            TestDriver::finish(false, Some("the ship has stopped moving"));
            return;
        }

        let objective_index = Autopilot::active_objective();
        let objective = objective_index.and_then(Player::get_objective);
        self.report_status(objective.as_ref());

        if Autopilot::in_gate() && Autopilot::player_behavior() == BehaviorType::Dock {
            return;
        }
        Autopilot::set_in_gate(false);
        let to_base = objective
            .as_ref()
            .is_some_and(|objective| Autopilot::objective_base(objective).is_some());
        let target = objective
            .as_ref()
            .filter(|_| !to_base)
            .and_then(|objective| {
                Self::objective_object(objective, objective_index.unwrap_or_default())
            });
        if let Some(target) = target.as_ref().filter(|target| Autopilot::is_gate(target)) {
            Autopilot::dock_at_gate(target);
            return;
        }

        let text = objective
            .as_ref()
            .map_or(StringId::None, |objective| objective.text.string_id.get());
        if to_base && (text != Self::RETURN_LOOT_TEXT || self.holds_mission_loot()) {
            self.return_to_base();
            return;
        }
        if text == Self::DESTROY_LOOT_TEXT
            && let Some(cargo) = self.mission_loot()
        {
            self.destroy(&cargo);
            return;
        }
        if let Some(enemy) = Self::nearest_hostile(ObjectKind::Ship) {
            self.fight(
                &enemy,
                &Autopilot::ship_of(&enemy).expect("The enemy is no ship."),
            );
            return;
        }
        if let Some(installation) = Self::nearest_hostile(ObjectKind::Solar) {
            self.destroy(&installation);
            return;
        }
        if (text == Self::TRACTOR_LOOT_TEXT || text == Self::RETURN_LOOT_TEXT)
            && let Some(loot) = self.mission_loot()
        {
            Autopilot::tractor(&loot);
            return;
        }
        if to_base {
            self.return_to_base();
            return;
        }
        if let Some(target) =
            target.filter(|target| !Autopilot::same(target, &Autopilot::player_object()))
        {
            Autopilot::order(
                target.get_id(),
                UserCommand::ManeuverGoto,
                BehaviorType::Goto,
            );
        }
    }
    fn objective_object(
        objective: &Rc<MissionObjective>,
        objective_index: i32,
    ) -> Option<Rc<dyn ClientGameObject>> {
        objective.get_object().or_else(|| {
            HudContactList::show_objective(objective_index);
            HudWaypoint::current()?.get_object()
        })
    }
    fn return_to_base(&self) {
        if Autopilot::fly_to(self.home.dock, self.home.position, self.home.system) {
            Autopilot::dock_at(
                self.home.dock,
                ObjectDatabase::find_by_id(self.home.dock, ObjectKind::Solar).as_ref(),
            );
        }
    }
    fn is_critical_loot(&mut self, archetype: ArchetypeId) -> bool {
        let mut ini = IniReader::new();
        if self.critical_loot.is_empty()
            && ContentData::open_ini(Some(CriticalLoot::FILE), &mut ini)
        {
            while ini.read_header() {
                while ini.is_header("critical_loot") && ini.read_value() {
                    if ini.is_value("archetype") {
                        self.critical_loot
                            .push(Archetype::get_equipment_id(IdString::new_name(Some(
                                &ini.get_string(0),
                            ))));
                    }
                }
            }
        }
        self.critical_loot.contains(&archetype)
    }
    fn holds_mission_loot(&mut self) -> bool {
        let items = Player::equipment().equip.borrow().clone();
        items
            .iter()
            .any(|item| self.is_critical_loot(item.get_archetype_id()))
    }
    fn mission_loot(&mut self) -> Option<Rc<dyn ClientGameObject>> {
        let nearest = Autopilot::nearest(ObjectKind::Loot, f32::MAX, |object| {
            Loot::cast_game_object(Autopilot::common_object(object).as_ref())
                .and_then(|loot| loot.contents_archetype())
                .is_some_and(|contents| self.is_critical_loot(contents.get_id()))
        })?;
        if nearest.get_id() != self.loot_id {
            self.loot_id = nearest.get_id();
            TestDriver::report(&format!(
                "the mission's loot is {:.0} m away",
                (nearest.get_position() - Autopilot::player_object().get_position()).length()
            ));
        }
        Some(nearest)
    }
    fn nearest_hostile(kind: ObjectKind) -> Option<Rc<dyn ClientGameObject>> {
        Autopilot::nearest(kind, Self::ENGAGE_RANGE, |object| {
            if NeuroNet::get_standing(Space::get_player().as_ref(), Some(object))
                != Standing::Hostile
            {
                return false;
            }
            if kind == ObjectKind::Ship {
                return Autopilot::ship_of(object).is_some_and(|ship| ship.get_hit_points() > 0.0);
            }
            Autopilot::solar_of(object).is_some_and(|solar| {
                solar.get_hit_points() > 0.0
                    && matches!(
                        solar.get_object_type(),
                        ObjectType::WeaponsPlatform
                            | ObjectType::DestroyableDepot
                            | ObjectType::MissionSatellite
                    )
            })
        })
    }
    fn fight(&mut self, enemy: &Rc<dyn ClientGameObject>, enemy_ship: &Rc<Ship>) {
        Autopilot::cruise_off(&Autopilot::player_ship());
        if enemy.get_id() != Autopilot::target_id() {
            if self.target_is_gone() {
                self.kills += 1;
                Autopilot::moved();
            }
            Autopilot::set_last_order(0);
        }
        Autopilot::engage(enemy, enemy_ship);
    }
    fn target_is_gone(&self) -> bool {
        let target = Autopilot::target_id();
        target != ObjectId::none()
            && ObjectDatabase::find_by_id(target, ObjectKind::Ship).is_none()
            && target != self.home.dock
    }
    fn destroy(&mut self, installation: &Rc<dyn ClientGameObject>) {
        let (gap, center, _) = Autopilot::approach(installation, Self::CLOSE_GAP, 0);
        let ship = Autopilot::player_ship();
        if gap < Self::FIRE_GAP {
            Autopilot::shoot(&ship, center, -ship.get_velocity());
        }
        if gap < Self::MISSILE_GAP {
            self.launch_missiles(&ship, center);
        }
    }
    fn launch_missiles(&mut self, ship: &Rc<Ship>, point: Vec3) {
        let now = Autopilot::game_now();
        if now.wrapping_sub(self.last_missile) >= Self::MISSILE_INTERVAL {
            self.last_missile = now;
            let (_, ammunition) = Autopilot::fire_launchers(ship, point, false);
            TestDriver::report(&format!(
                "launching missiles ({ammunition} guided rounds aboard)"
            ));
        }
    }
    fn report_status(&mut self, objective: Option<&Rc<MissionObjective>>) {
        let mut text = String::new();
        if let Some(objective) = objective {
            objective.text.format(&mut text, 255);
        }
        let now = Autopilot::game_now();
        if text == self.objective && now.wrapping_sub(self.last_status) < Self::STATUS_INTERVAL {
            return;
        }
        self.objective = text;
        self.last_status = now;
        let position = Autopilot::player_object().get_position();
        if Autopilot::routed() && Player::waypoint_count() > 0 {
            let mut route = String::new();
            for waypoint in (0..Player::waypoint_count()).filter_map(Autopilot::system_waypoint) {
                let id = waypoint.object_id.get();
                let marked = if id != ObjectId::none() {
                    ObjectDatabase::find_by_id(id, ObjectKind::Solar)
                } else {
                    None
                };
                let place = if marked.as_ref().is_some_and(Autopilot::is_gate) {
                    "lane"
                } else {
                    "point"
                };
                route += &format!(
                    " {place} {:.0} m;",
                    (waypoint.position.get() - position).length()
                );
            }
            TestDriver::report(&format!("route to the base:{route}"));
        }

        if self.phase == MissionRunPhase::Return {
            TestDriver::report(&format!(
                "the base is {:.0} m away{}; {} waypoint(s){}",
                (self.home.position - position).length(),
                if Player::system() == self.home.system {
                    ""
                } else {
                    " in another system"
                },
                Player::waypoint_count(),
                if WindowManager::neuro_net_dialog_open() {
                    ", a dialog is open"
                } else {
                    ""
                }
            ));
        }
        let mut place = Vec3::default();
        let mut distance = match objective
            .filter(|objective| objective.get_location(&mut place, &mut SystemId::none()))
        {
            Some(_) => format!("{:.0} m", (place - position).length()),
            None => "no place".to_string(),
        };
        let hostile = Self::nearest_hostile(ObjectKind::Ship).map(|enemy| {
            format!(
                "; hostile {:.0} m away",
                (enemy.get_position() - position).length()
            )
        });
        if let Some(installation) = Self::nearest_hostile(ObjectKind::Solar)
            .and_then(|installation| Autopilot::common_object(&installation))
        {
            let gap =
                (installation.get_center_of_mass() - position).length() - installation.get_radius();
            distance += &format!("; installation {gap:.0} m from its hull");
        }
        TestDriver::report(&format!(
            "objective {} \"{}\" ({distance}); {}{}; {} kills",
            objective.map_or(0, |objective| objective.text.string_id.get().0),
            self.objective,
            Autopilot::player_behavior().0,
            hostile.unwrap_or_default(),
            self.kills
        ));
    }
}
