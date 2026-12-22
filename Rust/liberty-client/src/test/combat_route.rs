use crate::bases::ScriptSequence;
use crate::flight::Hud;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::Space;
use crate::flight::Standing;
use crate::screens::NeuroNet;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::CollisionLog;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::common::ArchetypeMunitionSeekerType;
use liberty_game::common::Beam;
use liberty_game::common::CollisionGroupInstance;
use liberty_game::common::CollisionGroupTraverser;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameObject;
use liberty_game::common::GunEquip;
use liberty_game::common::ObjectId;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::PhysicsSystemRayHit;
use liberty_game::common::Projectile;
use liberty_game::common::ShieldEquip;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::Solar;
use liberty_game::common::ai::BehaviorType;
use liberty_game::common::ai::FaceType;
use liberty_game::server::ShipAiFaceDirective;
use liberty_game::server::ShipAiTrailDirective;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static COMBAT_ROUTE_TARGET_ID: Cell<ObjectId> = Cell::new(ObjectId::none());
    static COMBAT_ROUTE_TARGET_HEALTH: Cell<f32> = const { Cell::new(0.0) };
    static COMBAT_ROUTE_TARGET_PARTS: Cell<i32> = const { Cell::new(0) };
    static COMBAT_ROUTE_PICK_TIME: Cell<u64> = const { Cell::new(0) };
    static COMBAT_ROUTE_HIT: Cell<bool> = const { Cell::new(false) };
    static COMBAT_ROUTE_DAMAGED: Cell<bool> = const { Cell::new(false) };
    static COMBAT_ROUTE_SKIPPED_TARGETS: RefCell<Vec<ObjectId>> = const { RefCell::new(Vec::new()) };
    static COMBAT_ROUTE_BULLETS: RefCell<Vec<Rc<dyn GameObject>>> = const { RefCell::new(Vec::new()) };
}

struct CombatTurret {
    solar: Rc<Solar>,
    gun: Rc<GunEquip>,
    hit_points: f32,
    coasting: bool,
}

pub struct CombatRoute;

impl CombatRoute {
    pub const ROUTE: TestRoute = TestRoute::new("combat", || Box::pin(Self::run()));
    pub const MULTIPLAYER: TestRoute =
        TestRoute::new("combat-mp", || Box::pin(Self::run_multiplayer()));
    pub const TARGET_RANGE: f32 = 3000.0;
    pub const TRAIL_DISTANCE: f32 = 100.0;
    pub const LOOK_AHEAD_TIME: f32 = 5.0;
    pub const HIT_TIME: u64 = 8000;
    pub const CRUISE_SPEED: f32 = 150.0;
    pub const FIRE_FACING: f32 = 0.99;
    pub const COAST_DISTANCE: f32 = 200.0;
    fn target_ship() -> Option<Rc<Ship>> {
        ObjectDatabase::find_by_id(COMBAT_ROUTE_TARGET_ID.get(), ObjectKind::Ship)
            .and_then(|object| Autopilot::ship_of(&object))
    }
    fn living_groups(ship: &Rc<Ship>) -> Vec<Rc<CollisionGroupInstance>> {
        let manager = &ship.equipped_object_base().collision_group_manager;
        let traverser = CollisionGroupTraverser::new();
        std::iter::from_fn(|| manager.traverse(&traverser))
            .filter(|group| !group.is_destroyed())
            .collect()
    }
    pub fn health(ship: &Rc<Ship>) -> f32 {
        let shield = ShieldEquip::cast_equip_2(
            ship.equipped_object_base()
                .equip_manager
                .find_first(EquipType::Shield)
                .as_ref(),
        );
        let mut health =
            ship.get_hit_points() + shield.map_or(0.0, |shield| shield.get_hit_points());
        for group in Self::living_groups(ship) {
            health += group.get_hit_points();
        }
        health
    }
    pub fn aim_point(target_ship: &Rc<Ship>) -> Vector {
        let mut point = target_ship.get_position();
        let mut fewest = 0.0;
        for group in Self::living_groups(target_ship) {
            let mut middle = Vector::default();
            if group.get_center_of_mass(&mut middle)
                && (fewest == 0.0 || group.get_hit_points() < fewest)
            {
                point = middle;
                fewest = group.get_hit_points();
            }
        }
        point
    }
    pub fn pick_target(ship: &Rc<Ship>) {
        COMBAT_ROUTE_PICK_TIME.set(Autopilot::game_now());
        let player = Space::get_player();
        let mut nearest = None;
        let mut nearest_distance = Self::TARGET_RANGE;
        for object in Autopilot::objects(ObjectKind::Ship) {
            if player
                .as_ref()
                .is_some_and(|player| Autopilot::same(&object, player))
            {
                continue;
            }
            let Some(other) = Autopilot::ship_of(&object) else {
                continue;
            };
            if other.get_hit_points() <= 0.0
                || NeuroNet::get_standing(player.as_ref(), Some(&object)) != Standing::Hostile
                || other.get_velocity().magnitude() > Self::CRUISE_SPEED
                || COMBAT_ROUTE_SKIPPED_TARGETS
                    .with(|skipped| skipped.borrow().contains(&object.get_id()))
            {
                continue;
            }
            let distance = (object.get_position() + other.get_velocity() * Self::LOOK_AHEAD_TIME
                - Autopilot::player_object().get_position())
            .magnitude();
            if distance < nearest_distance {
                nearest = Some(object);
                nearest_distance = distance;
            }
        }
        let Some(nearest) = nearest else {
            return;
        };

        let target = nearest.get_id();
        COMBAT_ROUTE_TARGET_ID.set(target);
        COMBAT_ROUTE_HIT.set(false);
        let target_ship = Self::target_ship().expect("The target is no ship.");
        let health = Self::health(&target_ship);
        let parts = target_ship
            .equipped_object_base()
            .collision_group_manager
            .count_living();
        COMBAT_ROUTE_TARGET_HEALTH.set(health);
        COMBAT_ROUTE_TARGET_PARTS.set(parts);
        Hud::target_object(target, 0);

        let trail = ShipAiTrailDirective::new();
        trail.target.set(target);
        trail.distance.set(Self::TRAIL_DISTANCE);
        Autopilot::set_directive(ship, BehaviorType::Trail, Some(trail));
        let away = (nearest.get_position() - Autopilot::player_object().get_position()).magnitude();
        TestDriver::report(&format!(
            "target {target}, {away:.0} m away, {health:.0} hit points, {parts} parts"
        ));
    }
    pub fn fire_at(ship: &Rc<Ship>, point: Vector, velocity: Vector) {
        for gun in Autopilot::guns(ship) {
            let mut time = 0.0;
            if gun.munition_archetype().seeker.get() != ArchetypeMunitionSeekerType::None
                || !gun.is_active()
                || !GunEquip::compute_time_to_target(
                    point - gun.get_turret_origin(),
                    velocity,
                    gun.gun_archetype().base.muzzle_velocity.get(),
                    &mut time,
                )
            {
                continue;
            }
            Autopilot::player_object().fire_weapons(
                &[gun.get_id()],
                1,
                Some(point + velocity * time),
                Player::client_id(),
            );
        }

        let bullets = Autopilot::objects(ObjectKind::Beam)
            .iter()
            .filter_map(Autopilot::common_object)
            .filter(|object| {
                Beam::cast_game_object_3(Some(object))
                    .is_some_and(|beam| beam.get_owner() == ship.get_id())
            })
            .collect();
        let previous = COMBAT_ROUTE_BULLETS.with(|cell| cell.replace(bullets));
        drop(previous);
    }
    fn bullet_hit(target_ship: &Rc<Ship>) -> bool {
        let target: Rc<dyn GameObject> = target_ship.clone();
        let bullets = COMBAT_ROUTE_BULLETS.with(|cell| cell.borrow().clone());
        CollisionLog::contacts().iter().any(|contact| {
            CollisionLog::same(contact.first_root.as_ref(), &target)
                && bullets
                    .iter()
                    .any(|bullet| CollisionLog::same(Some(bullet), &contact.second))
        })
    }
    pub fn fight() {
        let Some(ship) = Autopilot::find_player_ship().filter(|ship| ship.get_hit_points() > 0.0)
        else {
            TestDriver::finish(false, Some("the player's ship is destroyed"));
            return;
        };
        let Some(target_ship) = Self::target_ship().filter(|ship| ship.get_hit_points() > 0.0)
        else {
            if COMBAT_ROUTE_DAMAGED.get() {
                TestDriver::report("the target is destroyed");
                TestDriver::finish(true, None);
            } else {
                Self::pick_target(&ship);
            }
            return;
        };

        if !COMBAT_ROUTE_HIT.get() && Self::bullet_hit(&target_ship) {
            COMBAT_ROUTE_HIT.set(true);
            TestDriver::report("a bullet hit the target");
        } else if !COMBAT_ROUTE_HIT.get()
            && (Autopilot::game_now().wrapping_sub(COMBAT_ROUTE_PICK_TIME.get()) > Self::HIT_TIME
                || target_ship.get_velocity().magnitude() > Self::CRUISE_SPEED)
        {
            COMBAT_ROUTE_SKIPPED_TARGETS
                .with(|skipped| skipped.borrow_mut().push(COMBAT_ROUTE_TARGET_ID.get()));
            Self::pick_target(&ship);
            return;
        }
        if COMBAT_ROUTE_HIT.get()
            && !COMBAT_ROUTE_DAMAGED.get()
            && Self::health(&target_ship) < COMBAT_ROUTE_TARGET_HEALTH.get()
        {
            COMBAT_ROUTE_DAMAGED.set(true);
            TestDriver::report(&format!(
                "the target is damaged, {:.0} hit points",
                Self::health(&target_ship)
            ));
        }
        if COMBAT_ROUTE_DAMAGED.get()
            && target_ship
                .equipped_object_base()
                .collision_group_manager
                .count_living()
                < COMBAT_ROUTE_TARGET_PARTS.get()
        {
            TestDriver::report("a part of the target came off");
            TestDriver::finish(true, None);
            return;
        }
        Self::fire_at(
            &ship,
            Self::aim_point(&target_ship),
            target_ship.get_velocity() - ship.get_velocity(),
        );
    }
    async fn run() {
        FlyRoute::start();
        RouteSteps::when(TestDriver::in_control_in_space).await;
        TestDriver::report("in space");
        loop {
            Self::fight();
            RouteSteps::next().await;
        }
    }
    pub fn face_position(ship: &Rc<Ship>, position: Vector, engine_kill: bool) {
        let face = ShipAiFaceDirective::new();
        face.face_type.set(FaceType::Position);
        face.target.set(ObjectId::none());
        face.position.set(position);
        face.engine_kill.set(engine_kill);
        Autopilot::set_directive(ship, BehaviorType::Face, Some(face));
    }
    fn in_sight(position: Vector, solar: &Rc<Solar>, gun: &Rc<GunEquip>) -> bool {
        let origin = gun.get_turret_origin();
        let hit = [PhysicsSystemRayHit::new()];
        let object: Rc<dyn GameObject> = solar.clone();
        if PhysicsSystem::find_ray_intersect(
            &object,
            position,
            origin + (origin - position) * 0.1,
            &hit,
        ) <= 0
        {
            return false;
        }
        let struck = hit[0]
            .object
            .borrow()
            .clone()
            .expect("The ray hit has no object.");
        let instance = struck
            .part_to_instance(hit[0].part.get())
            .or_else(|| struck.engine_object_base().instance.borrow().clone());
        solar.instance_to_sub_object_id(instance.as_ref()) == gun.get_id()
    }
    fn pick_turret(ship: &Rc<Ship>) -> Option<CombatTurret> {
        let position = ship.get_position();
        let mut nearest_distance = 0.0;
        let mut turret: Option<(Rc<Solar>, Rc<GunEquip>)> = None;
        for solar in Autopilot::objects(ObjectKind::Solar)
            .iter()
            .filter_map(Autopilot::solar_of)
        {
            for gun in Autopilot::guns(&solar) {
                let distance = (gun.get_turret_origin() - position).magnitude();
                if !gun.is_destroyed()
                    && (turret.is_none() || distance < nearest_distance)
                    && Self::in_sight(position, &solar, &gun)
                {
                    turret = Some((solar.clone(), gun));
                    nearest_distance = distance;
                }
            }
        }
        let (solar, gun) = turret?;
        let hit_points = gun.get_hit_points();
        Self::face_position(ship, gun.get_turret_origin(), false);
        TestDriver::report(&format!(
            "target turret {} of solar {}, {nearest_distance:.0} m away, {hit_points:.0} hit points",
            gun.get_id(),
            solar.get_id()
        ));
        Some(CombatTurret {
            solar,
            gun,
            hit_points,
            coasting: false,
        })
    }
    fn shoot_turret(turret: &mut Option<CombatTurret>) {
        let Some(ship) = Autopilot::find_player_ship().filter(|ship| ship.get_hit_points() > 0.0)
        else {
            TestDriver::finish(false, Some("the player's ship is destroyed"));
            return;
        };
        if let Some(turret) = turret
            .as_ref()
            .filter(|turret| turret.gun.get_hit_points() < turret.hit_points)
        {
            TestDriver::report(&format!(
                "the server damaged the turret, {:.0} hit points",
                turret.gun.get_hit_points()
            ));
            TestDriver::finish(true, None);
            return;
        }
        let position = ship.get_position();
        if turret
            .as_ref()
            .is_none_or(|turret| !Self::in_sight(position, &turret.solar, &turret.gun))
        {
            *turret = Self::pick_turret(&ship);
        }
        let Some(turret) = turret else {
            return;
        };

        let mut to_turret = turret.gun.get_turret_origin() - position;
        let distance = to_turret.magnitude();
        if !turret.coasting && distance < Self::COAST_DISTANCE {
            turret.coasting = true;
            Self::face_position(&ship, turret.gun.get_turret_origin(), true);
        }
        to_turret.normalize();
        if Vector::dot(Autopilot::forward(&ship), to_turret) > Self::FIRE_FACING {
            Self::fire_at(&ship, turret.gun.get_turret_origin(), -ship.get_velocity());
        }
    }
    async fn run_multiplayer() {
        ScriptSequence::set_transition_scripts(0.0);
        RouteSteps::join_server().await;
        RouteSteps::when(TestDriver::launch_and_fly).await;
        let mut turret = None;
        loop {
            Self::shoot_turret(&mut turret);
            RouteSteps::next().await;
        }
    }
}
