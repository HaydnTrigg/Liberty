use crate::flight::ClientGameObject;
use crate::flight::Hud;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::interface::UserCommand;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::Destination;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_engine::mathematics::Vector;
use liberty_game::common::CollisionGroupTraverser;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameObject;
use liberty_game::common::Loot;
use liberty_game::common::ObjectId;
use liberty_game::common::SimpleObject;
use liberty_game::common::Solar;
use liberty_game::common::ai::BehaviorType;
use std::rc::Rc;

#[derive(Clone, Copy, PartialEq, Debug)]
enum WreckRunPhase {
    FlyOut,
    Shoot,
    Loot,
    FlyBack,
}

pub struct WreckRunRoute {
    phase: WreckRunPhase,
    phase_start: u64,
    last_shot: u64,
    last_status: u64,
    loot_seen: u64,
    wreck: ObjectId,
    wreck_position: Vector,
    home: Destination,
    hit_points: f32,
    parts_hit_points: f32,
    pods: bool,
    shots: i32,
    held: i32,
    spot_shots: i32,
    spots: i32,
    spot: Option<Vector>,
    pod_hit_points: f32,
}

impl WreckRunRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("wreck-run", || Box::pin(Self::run()))
    };
    const APPROACH_GAP: f32 = 2000.0;
    const CLOSE_GAP: f32 = 200.0;
    const FIRE_GAP: f32 = 400.0;
    const WRECK_LOOT_RANGE: f32 = 2000.0;
    const STOPPED_SPEED: f32 = 2.0;
    const SPOT_GAP: f32 = 250.0;
    const SPOT_REACH: f32 = 50.0;
    const VOLLEYS_PER_SPOT: i32 = 10;
    const SHOT_INTERVAL: u64 = 500;
    const STATUS_INTERVAL: u64 = 10000;
    const NO_LOOT_TIME: u64 = 2000;
    const SHOOT_TIME: u64 = 120000;
    const LOOT_TIME: u64 = 240000;
    async fn run() {
        let wreck = TestDriver::variable("LIBERTY_TEST_WRECK");
        let position = Autopilot::read_position("LIBERTY_TEST_WRECK_POSITION");
        let (Some(wreck), Some(wreck_position), Some(home)) =
            (wreck, position, Destination::try_read())
        else {
            TestDriver::finish(false, Some("the wreck and the base are not set"));
            return;
        };
        RouteSteps::when(TestDriver::launch_and_fly).await;
        let mut route = Self {
            phase: WreckRunPhase::FlyOut,
            phase_start: 0,
            last_shot: 0,
            last_status: 0,
            loot_seen: 0,
            wreck: ObjectId::from_nickname(Some(&wreck)),
            wreck_position,
            home,
            hit_points: 0.0,
            parts_hit_points: 0.0,
            pods: false,
            shots: 0,
            held: 0,
            spot_shots: 0,
            spots: 0,
            spot: None,
            pod_hit_points: 0.0,
        };
        route.enter(WreckRunPhase::FlyOut);
        RouteSteps::every(|| route.update()).await;
    }
    fn enter(&mut self, phase: WreckRunPhase) {
        self.phase = phase;
        self.phase_start = Autopilot::game_now();
        Autopilot::moved();
    }
    fn update(&mut self) {
        if self.phase == WreckRunPhase::FlyBack && TestDriver::idle_in_base() {
            TestDriver::finish(true, None);
            return;
        }
        TestDriver::set_gun_aim(None);
        if !TestDriver::in_control_in_space() {
            return;
        }
        Autopilot::protect();
        Autopilot::give_cargo_when_asked();
        let wreck = ObjectDatabase::find_by_id(self.wreck, ObjectKind::Solar);
        self.report_status(wreck.as_ref());
        match self.phase {
            WreckRunPhase::FlyOut => self.fly_out(wreck.as_ref()),
            WreckRunPhase::Shoot => self.shoot(wreck.as_ref()),
            WreckRunPhase::Loot => self.loot(),
            WreckRunPhase::FlyBack => {
                let Destination {
                    dock,
                    system,
                    position,
                } = self.home;
                if Autopilot::stuck() {
                    TestDriver::finish(false, Some("the ship has stopped moving on the way back"));
                } else if Autopilot::fly_to(dock, position, system) {
                    Autopilot::dock_at(
                        dock,
                        ObjectDatabase::find_by_id(dock, ObjectKind::Solar).as_ref(),
                    );
                }
            }
        }
    }
    fn fly_out(&mut self, wreck: Option<&Rc<dyn ClientGameObject>>) {
        if Autopilot::stuck() {
            TestDriver::finish(
                false,
                Some("the ship has stopped moving on the way to the wreck"),
            );
            return;
        }
        if let Some(wreck) =
            wreck.filter(|wreck| !Autopilot::in_gate() && Self::gap(wreck) < Self::APPROACH_GAP)
        {
            let solar = Autopilot::solar_of(wreck).expect("The wreck is no solar.");
            self.hit_points = solar.get_hit_points();
            self.parts_hit_points = Self::parts_hit_points(&solar);
            self.pods = Self::mounted(&solar, EquipType::CargoPod).is_some();
            self.last_shot = Autopilot::game_now();
            self.spot = None;
            self.spot_shots = self.shots;
            self.spots = 0;
            self.pod_hit_points = f32::MAX;
            TestDriver::report(&format!(
                "at the wreck ({:.0} hit points{})",
                self.hit_points,
                if self.pods { ", cargo pods" } else { "" }
            ));
            self.enter(WreckRunPhase::Shoot);
        } else if Autopilot::fly_to(self.wreck, self.wreck_position, self.home.system) {
            Autopilot::order(self.wreck, UserCommand::ManeuverGoto, BehaviorType::Goto);
        }
    }
    fn is_hit(&self, solar: &Rc<Solar>, pod: Option<&Rc<dyn Equip>>) -> bool {
        if self.pods {
            return pod.is_none();
        }
        solar.get_hit_points() < self.hit_points
            || Self::mounted(solar, EquipType::External | EquipType::Cargo).is_none()
                && Self::parts_hit_points(solar) < self.parts_hit_points
    }
    fn shoot(&mut self, wreck: Option<&Rc<dyn ClientGameObject>>) {
        let solar = wreck.and_then(Autopilot::solar_of);
        let pod = solar
            .as_ref()
            .and_then(|solar| Self::mounted(solar, EquipType::CargoPod));
        let (Some(wreck), Some(solar)) = (
            wreck,
            solar.filter(|solar| !self.is_hit(solar, pod.as_ref())),
        ) else {
            TestDriver::report(&format!("the wreck is hit after {} volley(s)", self.shots));
            self.loot_seen = Autopilot::game_now();
            self.held = Self::held();
            self.enter(WreckRunPhase::Loot);
            return;
        };
        if Autopilot::game_now().wrapping_sub(self.phase_start) > Self::SHOOT_TIME {
            TestDriver::finish(
                false,
                Some(&format!(
                    "the wreck was not damaged by {} volley(s)",
                    self.shots
                )),
            );
            return;
        }
        if let Some(spot) = self.spot {
            if (spot - Autopilot::player_object().get_position()).magnitude() > Self::SPOT_REACH {
                if Autopilot::face(spot) {
                    PlayerControls::set_throttle(1.0);
                }
                return;
            }
            PlayerControls::set_throttle(0.0);
            self.spot = None;
        }
        let part = pod.as_ref().map_or(0, |pod| pod.get_id());
        let (gap, center, facing) = Autopilot::approach(wreck, Self::CLOSE_GAP, part);
        TestDriver::set_gun_aim(Some(center));
        if let Some(pod) = pod.filter(|pod| pod.get_hit_points() < self.pod_hit_points) {
            self.pod_hit_points = pod.get_hit_points();
            self.spot_shots = self.shots;
        }
        if self.pods && self.shots - self.spot_shots >= Self::VOLLEYS_PER_SPOT {
            self.spot = Some(self.next_spot(&solar, center));
            self.spot_shots = self.shots;
            TestDriver::report(&format!(
                "the cargo pod is undamaged by {} volley(s); shooting from another side",
                Self::VOLLEYS_PER_SPOT
            ));
            return;
        }
        let ship = Autopilot::player_ship();
        let stopped = ship.get_velocity().magnitude() < Self::STOPPED_SPEED;
        if facing
            && stopped
            && gap < Self::FIRE_GAP
            && Autopilot::game_now().wrapping_sub(self.last_shot) >= Self::SHOT_INTERVAL
        {
            self.last_shot = Autopilot::game_now();
            self.shots += 1;
            Hud::target_object(wreck.get_id(), part);
            Autopilot::shoot(&ship, center, -ship.get_velocity());
        }
    }
    fn next_spot(&mut self, wreck: &Rc<Solar>, pod: Vector) -> Vector {
        let up = Vector::new(0.0, 1.0, 0.0);
        let mut outward = pod - wreck.get_center_of_mass();
        if outward.magnitude_squared() < 1.0 {
            outward = Autopilot::player_object().get_position() - pod;
        }
        outward.normalize();
        let mut side = Vector::cross(outward, up);
        if side.magnitude_squared() < 1.0e-6 {
            side = Vector::new(1.0, 0.0, 0.0);
        }
        side.normalize();
        let direction = [outward, side, -side, up][(self.spots % 4) as usize];
        self.spots += 1;
        pod + direction * Self::SPOT_GAP
    }
    fn mounted(wreck: &Rc<Solar>, types: EquipType) -> Option<Rc<dyn Equip>> {
        wreck
            .equipped_object_base()
            .equip_manager
            .equipment(types, false)
            .find(|equip| !equip.is_destroyed())
    }
    fn parts_hit_points(wreck: &Rc<Solar>) -> f32 {
        let mut hit_points = wreck.get_hit_points();
        let traverser = CollisionGroupTraverser::new();
        while let Some(group) = wreck
            .equipped_object_base()
            .collision_group_manager
            .traverse(&traverser)
        {
            if !group.is_dead() {
                hit_points += group.get_hit_points();
            }
        }
        hit_points
    }
    fn loot(&mut self) {
        let now = Autopilot::game_now();
        let loot = Autopilot::nearest(ObjectKind::Loot, f32::MAX, |object| {
            (object.get_position() - self.wreck_position).magnitude() < Self::WRECK_LOOT_RANGE
                && Loot::cast_game_object(Autopilot::common_object(object).as_ref())
                    .is_none_or(|loot| loot.owner.get() != Player::ship_id())
        });
        if let Some(loot) = loot {
            self.loot_seen = now;
            if now.wrapping_sub(self.phase_start) > Self::LOOT_TIME {
                let free = Player::get_cargo_capacity() - Player::get_cargo_space_occupied();
                TestDriver::finish(
                    false,
                    Some(&format!(
                        "loot is left after {} seconds ({free:.0} of the hold free)",
                        Self::LOOT_TIME / 1000
                    )),
                );
                return;
            }
            Autopilot::tractor(&loot);
        } else if now.wrapping_sub(self.loot_seen) > Self::NO_LOOT_TIME {
            TestDriver::report(&format!(
                "no loot left; {} unit(s) taken into the hold",
                Self::held() - self.held
            ));
            Autopilot::set_routed(false);
            self.enter(WreckRunPhase::FlyBack);
        }
    }
    fn held() -> i32 {
        Player::equipment()
            .equip
            .borrow()
            .iter()
            .filter(|item| !item.is_equipped())
            .map(|item| item.count.get())
            .sum()
    }
    fn gap(object: &Rc<dyn ClientGameObject>) -> f32 {
        let common = Autopilot::common_object(object).expect("The object has no common object.");
        (common.get_center_of_mass() - Autopilot::player_object().get_position()).magnitude()
            - common.get_radius()
    }
    fn report_status(&mut self, wreck: Option<&Rc<dyn ClientGameObject>>) {
        let now = Autopilot::game_now();
        if now.wrapping_sub(self.last_status) < Self::STATUS_INTERVAL {
            return;
        }
        self.last_status = now;
        let seen = wreck.map_or("no wreck".to_string(), |wreck| {
            format!("wreck {:.0} m", Self::gap(wreck))
        });
        TestDriver::report(&format!(
            "{:?}; {seen}; {} waypoint(s); {}",
            self.phase,
            Player::waypoint_count(),
            Autopilot::player_behavior().0
        ));
    }
}
