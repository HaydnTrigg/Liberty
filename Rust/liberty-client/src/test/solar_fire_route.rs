use crate::common::FrameTiming;
use crate::flight::ClientGameObject;
use crate::flight::ClientMunitionBase;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::flight::Space;
use crate::test::Autopilot;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::TestHooks;
use liberty_game::common::Beam;
use liberty_game::common::EngineObject;
use liberty_game::common::Equip;
use liberty_game::common::GameObject;
use liberty_game::common::ObjectId;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::PhysicsSystemRayHit;
use liberty_game::common::Projectile;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;

thread_local! {
    static SOLAR_FIRE_ROUTE_FLYING: RefCell<Vec<(Rc<dyn ClientGameObject>, SolarFireShot)>> = const { RefCell::new(Vec::new()) };
    static SOLAR_FIRE_ROUTE_MUNITION_HITS: RefCell<Vec<(ObjectId, ObjectId, u16)>> = const { RefCell::new(Vec::new()) };
    static SOLAR_FIRE_ROUTE_COLLISIONS_WITH_PLAYER: Cell<i32> = const { Cell::new(0) };
    static SOLAR_FIRE_ROUTE_UNTRACKED_COLLISIONS: Cell<i32> = const { Cell::new(0) };
}

struct SolarFireShot {
    number: i32,
    owner: ObjectId,
    start: Vector,
    velocity: Vector,
    last: Vector,
    fired: f64,
    closest: f32,
    crossed_hull: Option<u32>,
    collided: Option<(ObjectId, u16)>,
    collisions: i32,
    hull_collisions: i32,
}

pub struct SolarFireRoute {
    player: ObjectId,
    radius: f32,
    shot_count: i32,
    ended: Vec<SolarFireShot>,
}

impl SolarFireRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("solar-fire", || Box::pin(Self::run()))
    };
    const DEFAULT_WATCH_SECONDS: f64 = 60.0;
    const FIRST_SHIELD_SUB_OBJECT: u16 = 0xFFF0;
    async fn run() {
        let watch_seconds = TestDriver::variable("LIBERTY_TEST_WATCH")
            .and_then(|seconds| seconds.trim().parse().ok())
            .filter(|&seconds: &f64| seconds > 0.0);
        let watch_seconds = watch_seconds.unwrap_or(Self::DEFAULT_WATCH_SECONDS);
        ClientMunitionBase::add_collided(Rc::new(|munition, other, sub_object| {
            let munition: Rc<dyn ClientGameObject> = munition.clone();
            Self::collided(&munition, other, sub_object);
        }));
        TestHooks::add_munition_hit(Rc::new(|attacker, target, sub_object| {
            SOLAR_FIRE_ROUTE_MUNITION_HITS
                .with(|hits| hits.borrow_mut().push((attacker, target, sub_object)));
        }));

        RouteSteps::when(TestDriver::in_control_in_space).await;
        let start_time = FrameTiming::total_time();
        let mut route = Self::enter_space();
        loop {
            if Space::get_player().is_none() {
                TestDriver::report("the player's ship was destroyed");
                route.summarise();
                return;
            }
            if TestDriver::in_control_in_space() {
                let ship = Autopilot::player_ship();
                PlayerControls::set_throttle(0.0);
                let now = FrameTiming::total_time();
                if now == start_time {
                    Self::report_turrets(&ship);
                }
                route.track(&ship, now);
                if now - start_time >= watch_seconds {
                    route.summarise();
                    return;
                }
            }
            RouteSteps::next().await;
        }
    }
    fn enter_space() -> Self {
        let ship = Autopilot::player_ship();
        let player = Autopilot::player_object();
        let at = player.get_position();
        let common_at = ship.get_position();
        let orientation = player.get_orientation();
        let radius = ship.get_radius();
        TestDriver::report(&format!(
            "in space at {:.2} {:.2} {:.2} ({:.2} {:.2} {:.2} on the common ship), orientation {:.4} {:.4} {:.4} / {:.4} {:.4} {:.4} / {:.4} {:.4} {:.4}, radius {radius:.1} m, archetype {}",
            at.x,
            at.y,
            at.z,
            common_at.x,
            common_at.y,
            common_at.z,
            orientation.m00,
            orientation.m01,
            orientation.m02,
            orientation.m10,
            orientation.m11,
            orientation.m12,
            orientation.m20,
            orientation.m21,
            orientation.m22,
            ship.get_archetype()
                .archetype_root_base()
                .nickname
                .get()
                .get_string()
        ));
        Self {
            player: player.get_id(),
            radius,
            shot_count: 0,
            ended: Vec::new(),
        }
    }
    fn collided(
        munition: &Rc<dyn ClientGameObject>,
        other: &Rc<dyn ClientGameObject>,
        sub_object: u16,
    ) {
        let is_player = other.is_player();
        let id = other.get_id();
        SOLAR_FIRE_ROUTE_FLYING.with(|flying| {
            let mut flying = flying.borrow_mut();
            let shot = flying
                .iter_mut()
                .find(|(object, _)| Autopilot::same(object, munition))
                .map(|(_, shot)| shot);
            if is_player {
                SOLAR_FIRE_ROUTE_COLLISIONS_WITH_PLAYER
                    .set(SOLAR_FIRE_ROUTE_COLLISIONS_WITH_PLAYER.get() + 1);
                if shot.is_none() {
                    SOLAR_FIRE_ROUTE_UNTRACKED_COLLISIONS
                        .set(SOLAR_FIRE_ROUTE_UNTRACKED_COLLISIONS.get() + 1);
                }
            }
            if let Some(shot) = shot {
                shot.collisions += 1;
                if is_player && sub_object < Self::FIRST_SHIELD_SUB_OBJECT {
                    shot.hull_collisions += 1;
                }
                shot.collided.get_or_insert((id, sub_object));
            }
        });
    }
    fn report_turrets(ship: &Rc<Ship>) {
        for solar in Autopilot::objects(ObjectKind::Solar)
            .iter()
            .filter_map(Autopilot::solar_of)
        {
            let solar_id = solar.get_id();
            for gun in Autopilot::guns(&solar) {
                let origin = gun.get_turret_origin();
                let distance = (origin - ship.get_position()).magnitude();
                if distance < 3000.0 {
                    TestDriver::report(&format!(
                        "turret {} of {solar_id} at {:.1} {:.1} {:.1}, {distance:.1} m from the ship, muzzle velocity {:.0} m/s",
                        gun.get_id(),
                        origin.x,
                        origin.y,
                        origin.z,
                        gun.gun_archetype().base.muzzle_velocity.get()
                    ));
                }
            }
        }
    }
    fn track(&mut self, ship: &Rc<Ship>, now: f64) {
        let center = ship.get_position();
        let mut flying =
            SOLAR_FIRE_ROUTE_FLYING.with(|flying| std::mem::take(&mut *flying.borrow_mut()));
        let mut seen = Vec::new();
        for object in Autopilot::objects(ObjectKind::Beam) {
            let Some(beam) = Beam::cast_game_object_3(Autopilot::common_object(&object).as_ref())
                .filter(|beam| beam.get_owner() != self.player)
            else {
                continue;
            };
            let position = beam.get_position();
            let index = flying
                .iter()
                .position(|(flown, _)| Autopilot::same(flown, &object))
                .unwrap_or_else(|| {
                    self.shot_count += 1;
                    let shot = SolarFireShot {
                        number: self.shot_count,
                        owner: beam.get_owner(),
                        start: position,
                        velocity: beam.velocity.get(),
                        last: position,
                        fired: now,
                        closest: f32::MAX,
                        crossed_hull: None,
                        collided: None,
                        collisions: 0,
                        hull_collisions: 0,
                    };
                    flying.push((object.clone(), shot));
                    flying.len() - 1
                });
            flying[index].1.step(ship, center, position);
            seen.push(object);
        }
        let (still, gone): (Vec<_>, Vec<_>) = flying
            .into_iter()
            .partition(|(object, _)| seen.iter().any(|seen| Autopilot::same(seen, object)));
        SOLAR_FIRE_ROUTE_FLYING.with(|flying| *flying.borrow_mut() = still);
        for (_, shot) in gone {
            shot.describe(self.player, self.radius);
            self.ended.push(shot);
        }
    }
    fn summarise(&self) {
        let (mut hit_player, mut crossed, mut passed_through, mut missed, mut hit_other) =
            (0, 0, 0, 0, 0);
        for shot in &self.ended {
            match shot.collided {
                Some((with, _)) if with == self.player => hit_player += 1,
                Some(_) => hit_other += 1,
                None if shot.crossed_hull.is_some() => crossed += 1,
                None if shot.closest < self.radius => passed_through += 1,
                None => missed += 1,
            }
        }
        let mut hits = SOLAR_FIRE_ROUTE_MUNITION_HITS.with(|hits| hits.borrow().clone());
        hits.retain(|&(_, target, _)| target == self.player);
        let ended = self.ended.len();
        TestDriver::report(&format!(
            "{ended} client shots ended: {hit_player} hit the player, {crossed} crossed the hull without a collision, {passed_through} passed within the ship's {:.1} m radius without a collision, {missed} missed, {hit_other} hit something else; {} client munition collisions with the player ({} by shots never seen in flight); {} munition hits on the player reported to the server",
            self.radius,
            SOLAR_FIRE_ROUTE_COLLISIONS_WITH_PLAYER.get(),
            SOLAR_FIRE_ROUTE_UNTRACKED_COLLISIONS.get(),
            hits.len()
        ));
        let mut by_attacker = BTreeMap::new();
        for (attacker, _, sub_object) in hits {
            *by_attacker
                .entry(format!("attacker {attacker} sub-object {sub_object}"))
                .or_insert(0) += 1;
        }
        for (key, count) in by_attacker {
            TestDriver::report(&format!("  {count} munition hits from {key}"));
        }
        if ended == 0 {
            TestDriver::finish(false, Some("no shots were fired at the player"));
            return;
        }
        let through = crossed + passed_through;
        TestDriver::finish(
            through == 0,
            Some(&format!(
                "{through} of {ended} shots went through the ship without a collision"
            )),
        );
    }
}

impl SolarFireShot {
    fn step(&mut self, ship: &Rc<Ship>, center: Vector, to: Vector) {
        let from = self.last;
        self.last = to;
        let along = to - from;
        let length = along.magnitude();
        let mut closest = (from - center).magnitude();
        if length >= 0.001 {
            let direction = along * (1.0 / length);
            let reached = Vector::dot(center - from, direction).clamp(0.0, length);
            closest = (from + direction * reached - center).magnitude();
            if self.crossed_hull.is_none() && closest < ship.get_radius() * 2.0 {
                let hits: Vec<Rc<PhysicsSystemRayHit>> =
                    (0..8).map(|_| PhysicsSystemRayHit::new()).collect();
                let ship: Rc<dyn GameObject> = ship.clone();
                if PhysicsSystem::find_ray_intersect(&ship, from, to, &hits) > 0 {
                    self.crossed_hull = Some(hits[0].part.get());
                }
            }
        }
        if closest < self.closest {
            self.closest = closest;
        }
    }
    fn describe(&self, player: ObjectId, radius: f32) {
        let outcome = match (self.collided, self.crossed_hull) {
            (Some((with, sub_object)), _) if with == player => {
                format!("hit the player, sub-object {sub_object}")
            }
            (Some((with, _)), _) => format!("hit {with}"),
            (None, Some(part)) => format!("CROSSED THE HULL (part {part:X}) WITHOUT A COLLISION"),
            (None, None) if self.closest < radius => {
                "PASSED THROUGH THE SHIP WITHOUT A COLLISION".to_string()
            }
            (None, None) => "missed".to_string(),
        };
        let Self {
            number,
            owner,
            fired,
            start,
            velocity,
            closest,
            collisions,
            hull_collisions,
            ..
        } = self;
        TestDriver::report(&format!(
            "shot {number} from {owner} at {fired:.2} s, start {:.1} {:.1} {:.1}, velocity {:.1} {:.1} {:.1}, closest {closest:.1} m: {outcome}, {collisions} collisions ({hull_collisions} on the hull)",
            start.x, start.y, start.z, velocity.x, velocity.y, velocity.z
        ));
    }
}
