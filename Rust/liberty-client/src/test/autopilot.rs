use crate::common::FrameTiming;
use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::Hud;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::flight::Space;
use crate::flight::WeaponGroups;
use crate::interface::ControlNotification;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::interface::WindowCast;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use crate::screens::MissionObjective;
use crate::screens::NeuroNetMissionMessage;
use crate::screens::Player;
use crate::screens::PlayerWaypoint;
use crate::test::CombatRoute;
use crate::test::TestDriver;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::TestHooks;
use liberty_game::common::ArchetypeMunitionSeekerType;
use liberty_game::common::BaseId;
use liberty_game::common::DirectiveInfo;
use liberty_game::common::DirectiveInfoKind;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::FormattedArgumentType;
use liberty_game::common::GameObject;
use liberty_game::common::GunEquip;
use liberty_game::common::LauncherEquip;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ObjectType;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::PhysicsSystemRayHit;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::Solar;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use liberty_game::common::ai::BehaviorManager;
use liberty_game::common::ai::BehaviorType;
use liberty_game::content::systems::SystemPaths;
use liberty_game::server::ConnectionType;
use liberty_game::server::GotoType;
use liberty_game::server::ObjectiveKind;
use liberty_game::server::ShipAiDirectivePriority;
use liberty_game::server::ShipAiDockDirective;
use liberty_game::server::ShipAiGotoDirective;
use liberty_game::server::ShipAiOperation;
use liberty_game::server::ShipAiTrailDirective;
use liberty_game::server::space::SpaceObjects;
use std::cell::Cell;
use std::rc::Rc;

thread_local! {
    static AUTOPILOT_NO_CRUISE: Cell<bool> = const { Cell::new(false) };
    static AUTOPILOT_TARGET_ID: Cell<ObjectId> = Cell::new(ObjectId::none());
    static AUTOPILOT_LAST_ORDER: Cell<u64> = const { Cell::new(0) };
    static AUTOPILOT_IN_GATE: Cell<bool> = const { Cell::new(false) };
    static AUTOPILOT_ROUTED: Cell<bool> = const { Cell::new(false) };
    static AUTOPILOT_ROUTE_ASKED: Cell<u64> = const { Cell::new(0) };
    static AUTOPILOT_WAITING: Cell<bool> = const { Cell::new(false) };
    static AUTOPILOT_LAST_POSITION: Cell<Vector> = Cell::new(Vector::default());
    static AUTOPILOT_MOVED_TIME: Cell<u64> = const { Cell::new(0) };
    static AUTOPILOT_GOAL: Cell<Vector> = Cell::new(Vector::default());
}

#[derive(Clone, Copy, Default, PartialEq)]
pub struct Destination {
    pub dock: ObjectId,
    pub system: SystemId,
    pub position: Vector,
}

impl Destination {
    pub fn try_read() -> Option<Destination> {
        let dock = TestDriver::variable("LIBERTY_TEST_DOCK")?;
        let system = TestDriver::variable("LIBERTY_TEST_DOCK_SYSTEM")?;
        let position = Autopilot::read_position("LIBERTY_TEST_DOCK_POSITION")?;
        Some(Destination {
            dock: ObjectId::from_nickname(Some(&dock)),
            system: Universe::get_system_id(Some(&system)),
            position,
        })
    }
}

pub struct Autopilot;

impl Autopilot {
    pub const ORDER_INTERVAL: u64 = 500;
    const DOCK_RANGE: f32 = 5000.0;
    const SLOW_ARRIVAL: f32 = 200.0;
    const SLOW_DOCK_RANGE: f32 = 1000.0;
    const STILL_TIME: u64 = 90000;
    const FACING: f32 = 0.98;
    const AHEAD: f32 = 0.7;
    const TRACTOR_RANGE: f32 = 1500.0;
    pub const FIRE_RANGE: f32 = 1000.0;
    pub const TRAIL_DISTANCE: f32 = 150.0;
    pub const BOOST_RANGE: f32 = 500.0;
    const OFFSETS: [Vector; 13] = [
        Vector::new(0.0, 0.0, 0.0),
        Vector::new(0.15, 0.0, 0.0),
        Vector::new(-0.15, 0.0, 0.0),
        Vector::new(0.0, 0.15, 0.0),
        Vector::new(0.0, -0.15, 0.0),
        Vector::new(0.0, 0.0, 0.15),
        Vector::new(0.0, 0.0, -0.15),
        Vector::new(0.4, 0.0, 0.0),
        Vector::new(-0.4, 0.0, 0.0),
        Vector::new(0.0, 0.4, 0.0),
        Vector::new(0.0, -0.4, 0.0),
        Vector::new(0.0, 0.0, 0.4),
        Vector::new(0.0, 0.0, -0.4),
    ];
    pub fn no_cruise() -> bool {
        AUTOPILOT_NO_CRUISE.get()
    }
    pub fn set_no_cruise(value: bool) {
        AUTOPILOT_NO_CRUISE.set(value);
    }
    pub fn target_id() -> ObjectId {
        AUTOPILOT_TARGET_ID.get()
    }
    pub fn set_target_id(value: ObjectId) {
        AUTOPILOT_TARGET_ID.set(value);
    }
    pub fn last_order() -> u64 {
        AUTOPILOT_LAST_ORDER.get()
    }
    pub fn set_last_order(value: u64) {
        AUTOPILOT_LAST_ORDER.set(value);
    }
    pub fn can_order() -> bool {
        Self::game_now().wrapping_sub(Self::last_order()) >= Self::ORDER_INTERVAL
    }
    pub fn in_gate() -> bool {
        AUTOPILOT_IN_GATE.get()
    }
    pub fn set_in_gate(value: bool) {
        AUTOPILOT_IN_GATE.set(value);
    }
    pub fn routed() -> bool {
        AUTOPILOT_ROUTED.get()
    }
    pub fn set_routed(value: bool) {
        AUTOPILOT_ROUTED.set(value);
    }
    pub fn game_now() -> u64 {
        (FrameTiming::total_time() * 1000.0) as u64
    }
    pub fn player_object() -> Rc<dyn ClientGameObject> {
        Space::get_player().expect("There is no player ship.")
    }
    pub fn find_player_ship() -> Option<Rc<Ship>> {
        Space::get_player().and_then(|player| Self::ship_of(&player))
    }
    pub fn player_ship() -> Rc<Ship> {
        Self::ship_of(&Self::player_object()).expect("The player's object is no ship.")
    }
    pub fn common_object(object: &Rc<dyn ClientGameObject>) -> Option<Rc<dyn GameObject>> {
        object.linked_space_object_base().link.common_object()
    }
    pub fn ship_of(object: &Rc<dyn ClientGameObject>) -> Option<Rc<Ship>> {
        Ship::cast_game_object_2(Self::common_object(object).as_ref())
    }
    pub fn solar_of(object: &Rc<dyn ClientGameObject>) -> Option<Rc<Solar>> {
        Solar::cast_game_object_2(Self::common_object(object).as_ref())
    }
    pub fn manager(ship: &Rc<Ship>) -> Rc<BehaviorManager> {
        ship.get_behavior_interface()
            .expect("The ship has no behavior manager.")
    }
    pub fn behavior(ship: &Rc<Ship>) -> BehaviorType {
        Self::manager(ship).current_behavior.get()
    }
    pub fn player_behavior() -> BehaviorType {
        Self::behavior(&Self::player_ship())
    }
    pub fn set_directive(
        ship: &Rc<Ship>,
        behavior: BehaviorType,
        operation: Option<Rc<dyn ShipAiOperation>>,
    ) -> bool {
        let directive = DirectiveInfo::new();
        directive.behavior.set(behavior);
        directive
            .fire_weapons
            .set(ShipAiDirectivePriority::HoldFire);
        directive.kind.set(DirectiveInfoKind::Behavior);
        Self::manager(ship).set_current_directive(&directive, operation.as_ref())
    }
    pub fn guns<T: EquippedObject>(object: &Rc<T>) -> Vec<Rc<GunEquip>> {
        object
            .equipped_object_base()
            .equip_manager
            .equipment(EquipType::Gun, false)
            .filter_map(|equipment| GunEquip::cast_equip_3(Some(&equipment)))
            .collect()
    }
    pub fn objects(kind: ObjectKind) -> Vec<Rc<dyn ClientGameObject>> {
        std::iter::successors(ObjectDatabase::first(kind), |object| {
            object.client_game_object_base().next.borrow().clone()
        })
        .collect()
    }
    pub fn forward(ship: &Rc<Ship>) -> Vector {
        -ship.get_orientation().get_k()
    }
    pub fn system_waypoint(index: i32) -> Option<Rc<PlayerWaypoint>> {
        Player::get_waypoint(index).filter(|waypoint| waypoint.system_id.get() == Player::system())
    }
    pub fn protect() {
        Self::protect_ship(Self::player_object().get_id());
    }
    pub fn protect_from_launch() {
        TestHooks::add_ship_launched(Rc::new(Self::protect_ship));
    }
    fn protect_ship(ship: ObjectId) {
        SpaceObjects::set_invulnerability(ship, true, true, 0.0);
    }
    pub fn order(target: ObjectId, command: UserCommand, behavior: BehaviorType) {
        if Self::player_behavior() == behavior && target == Self::target_id() || !Self::can_order()
        {
            return;
        }
        Self::set_last_order(Self::game_now());
        Self::set_target_id(target);
        Hud::target_object(target, 0);
        if Self::no_cruise() && command == UserCommand::ManeuverGoto {
            let radius = ObjectDatabase::find_by_id(target, ObjectKind::Any)
                .and_then(|object| Self::common_object(&object))
                .map_or(0.0, |object| object.get_radius());
            let slow = ShipAiGotoDirective::new();
            slow.goto_type.set(GotoType::Object);
            slow.target.set(target);
            slow.range
                .set((radius + Self::SLOW_ARRIVAL).min(Self::SLOW_DOCK_RANGE - Self::SLOW_ARRIVAL));
            slow.no_cruise.set(true);
            Self::set_directive(&Self::player_ship(), BehaviorType::Goto, Some(slow));
            return;
        }
        KeyMap::send_event(command, false);
    }
    pub fn dock_at(target: ObjectId, object: Option<&Rc<dyn ClientGameObject>>) {
        let range = if Self::no_cruise() {
            Self::SLOW_DOCK_RANGE
        } else {
            Self::DOCK_RANGE
        };
        if object.is_some_and(|object| {
            (object.get_position() - Self::player_object().get_position()).magnitude() > range
        }) {
            Self::order(target, UserCommand::ManeuverGoto, BehaviorType::Goto);
            return;
        }
        if object
            .and_then(Self::solar_of)
            .is_some_and(|solar| solar.get_object_type() == ObjectType::AirlockGate)
        {
            Self::directed_dock(target);
            return;
        }
        Self::order(target, UserCommand::ManeuverDock, BehaviorType::Dock);
    }
    fn directed_dock(target: ObjectId) {
        let ship = Self::player_ship();
        if Self::behavior(&ship) == BehaviorType::Dock && target == Self::target_id()
            || !Self::can_order()
        {
            return;
        }
        Self::set_last_order(Self::game_now());
        Self::set_target_id(target);
        let dock = ShipAiDockDirective::new();
        dock.target.set(target);
        Self::set_directive(&ship, BehaviorType::Dock, Some(dock));
    }
    pub fn dock_at_gate(gate: &Rc<dyn ClientGameObject>) {
        Self::dock_at(gate.get_id(), Some(gate));
        Self::set_in_gate(Self::player_behavior() == BehaviorType::Dock);
    }
    pub fn fly_to(object: ObjectId, destination: Vector, system: SystemId) -> bool {
        if Self::in_gate() {
            if Self::player_behavior() == BehaviorType::Dock {
                return false;
            }
            Self::set_in_gate(false);
            Self::set_routed(false);
            PlayerControls::set_throttle(0.0);
        }
        let current = Player::system();
        if current != system
            && SystemPaths::get_path(current, system, ConnectionType::JumpGate).len() < 2
        {
            let hole = SystemPaths::get_next_jump(current, system, ConnectionType::Any);
            let mut place = Vector::default();
            SystemPaths::get_jump_position(current, hole, &mut place);
            if Self::fly_to(hole, place, current) {
                Self::dock_at(
                    hole,
                    ObjectDatabase::find_by_id(hole, ObjectKind::Solar).as_ref(),
                );
                Self::set_in_gate(Self::player_behavior() == BehaviorType::Dock);
            }
            return false;
        }
        let position = Self::player_object().get_position();
        if !Self::routed() {
            Self::set_routed(true);
            AUTOPILOT_ROUTE_ASKED.set(Self::game_now());
            Player::clear_waypoints();
            Player::request_best_path(position, destination, object, system);
            return false;
        }

        let asked = || Self::game_now().wrapping_sub(AUTOPILOT_ROUTE_ASKED.get());
        let next = Self::system_waypoint(0);
        if (next
            .as_ref()
            .is_none_or(|next| next.object_id.get() == object)
            || Player::waypoint_count() == 1)
            && ObjectDatabase::find_by_id(object, ObjectKind::Solar).is_some()
        {
            return Player::system() == system
                && (next.is_some() || asked() > Self::ORDER_INTERVAL);
        }
        let Some(next) = next else {
            Self::set_routed(asked() <= Self::ORDER_INTERVAL);
            return false;
        };
        let next_id = next.object_id.get();
        let gate = if next_id != ObjectId::none() {
            ObjectDatabase::find_by_id(next_id, ObjectKind::Solar)
        } else {
            None
        };
        if let Some(gate) = gate.filter(Self::is_gate) {
            let goal =
                Self::system_waypoint(1).map_or(destination, |waypoint| waypoint.position.get());
            let Some(entry) = Self::ring_toward(&gate, goal) else {
                Player::remove_waypoint(0);
                return false;
            };
            if let Some(down) = Self::down_ring(&entry) {
                if !AUTOPILOT_WAITING.get() {
                    TestDriver::report("waiting for the disrupted lane");
                }
                AUTOPILOT_WAITING.set(true);
                if (down.get_position() - position).magnitude() > Self::DOCK_RANGE {
                    Self::order(down.get_id(), UserCommand::ManeuverGoto, BehaviorType::Goto);
                } else {
                    PlayerControls::set_throttle(0.0);
                }
                Self::moved();
            } else {
                AUTOPILOT_WAITING.set(false);
                Self::dock_at_gate(&entry);
            }
            return false;
        }
        if (next.position.get() - position).magnitude() < Self::DOCK_RANGE / 5.0 {
            Player::remove_waypoint(0);
            return false;
        }
        let marker = if next_id != ObjectId::none() {
            ObjectDatabase::find_by_id(next_id, ObjectKind::Any)
        } else {
            None
        };
        match marker {
            Some(marker) => Self::order(
                marker.get_id(),
                UserCommand::ManeuverGoto,
                BehaviorType::Goto,
            ),
            None => Self::goto_position(next.position.get(), Self::DOCK_RANGE / 10.0),
        }
        false
    }
    pub fn goto_position(place: Vector, range: f32) {
        let ship = Self::player_ship();
        if Self::behavior(&ship) == BehaviorType::Goto
            && (place - AUTOPILOT_GOAL.get()).magnitude() < range
            || !Self::can_order()
        {
            return;
        }
        Self::set_last_order(Self::game_now());
        AUTOPILOT_GOAL.set(place);
        Self::set_target_id(ObjectId::none());
        PlayerControls::set_throttle(1.0);
        let go = ShipAiGotoDirective::new();
        go.goto_type.set(GotoType::Position);
        go.position.set(place);
        go.range.set(range / 2.0);
        Self::set_directive(&ship, BehaviorType::Goto, Some(go));
    }
    fn ring_toward(
        gate: &Rc<dyn ClientGameObject>,
        goal: Vector,
    ) -> Option<Rc<dyn ClientGameObject>> {
        let mut forward = false;
        if gate.get_lane_direction(Self::player_object().get_transform(), &mut forward)
            != ObjectResult::Ok
        {
            return Some(gate.clone());
        }
        let mut carried = Self::next_ring(gate, forward);
        if carried.is_none() {
            forward = !forward;
            carried = Self::next_ring(gate, forward);
        }
        if carried.is_none_or(|carried| {
            (carried.get_position() - goal).magnitude() < (gate.get_position() - goal).magnitude()
        }) {
            return Some(gate.clone());
        }
        Self::next_ring(gate, !forward)
    }
    fn next_ring(
        ring: &Rc<dyn ClientGameObject>,
        forward: bool,
    ) -> Option<Rc<dyn ClientGameObject>> {
        let mut id = ObjectId::none();
        if ring.traverse_rings(&mut id, forward) == ObjectResult::Ok {
            ObjectDatabase::find_by_id(id, ObjectKind::Solar)
        } else {
            None
        }
    }
    fn down_ring(ring: &Rc<dyn ClientGameObject>) -> Option<Rc<dyn ClientGameObject>> {
        [
            Some(ring.clone()),
            Self::next_ring(ring, true),
            Self::next_ring(ring, false),
        ]
        .into_iter()
        .flatten()
        .find(|near| {
            let mut health = 1.0;
            near.get_status(&mut health);
            health < 1.0
        })
    }
    pub fn listed(object: &Rc<dyn ClientGameObject>) -> bool {
        object
            .as_client_simple()
            .is_some_and(|simple| simple.client_simple_base().listed.get())
    }
    pub fn active_objective() -> Option<i32> {
        (0..Player::get_objective_count()).find(|&index| {
            let kind = Player::require_objective(index).state.get().kind;
            kind != ObjectiveKind::Hidden && kind != ObjectiveKind::Done
        })
    }
    pub fn objective_base(objective: &Rc<MissionObjective>) -> Option<BaseId> {
        let arguments =
            std::iter::successors(objective.text.arguments.borrow().clone(), |argument| {
                argument.next.borrow().clone()
            });
        arguments
            .filter(|argument| argument.r#type.get() == FormattedArgumentType::Base)
            .map(|argument| BaseId::new(argument.number.get()))
            .next()
    }
    pub fn is_gate(object: &Rc<dyn ClientGameObject>) -> bool {
        Self::solar_of(object).is_some_and(|solar| {
            matches!(
                solar.get_object_type(),
                ObjectType::TradelaneRing
                    | ObjectType::JumpGate
                    | ObjectType::JumpHole
                    | ObjectType::AirlockGate
            )
        })
    }
    pub fn stuck() -> bool {
        let position = Self::player_object().get_position();
        if AUTOPILOT_MOVED_TIME.get() == 0
            || (position - AUTOPILOT_LAST_POSITION.get()).magnitude() > 100.0
        {
            AUTOPILOT_LAST_POSITION.set(position);
            AUTOPILOT_MOVED_TIME.set(Self::game_now());
        }
        Self::game_now().wrapping_sub(AUTOPILOT_MOVED_TIME.get()) > Self::STILL_TIME
    }
    pub fn cargo_scan_window() -> Option<Rc<NeuroNetMissionMessage>> {
        let window = NeuroNetMissionMessage::cast_window(&WindowManager::find(Some(
            "NeuroNetMissionMessage",
        ))?)?;
        let asked = window.drop_cargo_button.borrow().is_some();
        asked.then_some(window)
    }
    pub fn give_cargo_when_asked() {
        if let Some(window) = Self::cargo_scan_window() {
            TestDriver::report("dropping the cargo a scan asks for");
            let button = window
                .drop_cargo_button
                .borrow()
                .clone()
                .map(|button| button as Rc<dyn WindowControl>);
            window.handle_message(ControlNotification::Clicked, button.as_ref(), 0);
        }
    }
    pub fn moved() {
        AUTOPILOT_MOVED_TIME.set(0);
    }
    pub fn cruise_off(ship: &Rc<Ship>) {
        if ship.is_cruise_active() {
            PlayerControls::set_cruise(false);
        }
    }
    pub fn approach(
        target: &Rc<dyn ClientGameObject>,
        close_gap: f32,
        part: u16,
    ) -> (f32, Vector, bool) {
        let ship = Self::player_ship();
        Self::cruise_off(&ship);
        let object = Self::common_object(target).expect("The target has no common object.");
        let mut center = object.get_center_of_mass();
        let mut exact = part != 0
            && object
                .as_equipped_object()
                .expect("The target has no equipment.")
                .get_sub_object_center_of_mass(part, &mut center);
        if !exact && let Some(hull) = Self::hull_point(target, center) {
            center = hull;
            exact = true;
        }
        let to_center = center - Self::player_object().get_position();
        let distance = to_center.magnitude();
        let gap = if exact {
            distance
        } else {
            distance - object.get_radius()
        };
        let facing = Vector::dot(Self::forward(&ship), to_center) > Self::FACING * distance;
        if Self::can_order() {
            Self::set_last_order(Self::game_now());
            Self::set_target_id(target.get_id());
            Hud::target_object(Self::target_id(), part);
            if !facing || Self::behavior(&ship) == BehaviorType::Trail {
                CombatRoute::face_position(&ship, center, false);
            }
        }
        if facing {
            PlayerControls::set_throttle(if gap > close_gap { 1.0 } else { 0.0 });
        } else if Vector::dot(Self::forward(&ship), to_center) < Self::AHEAD * distance
            && PlayerControls::get_throttle() != 0.0
        {
            PlayerControls::set_throttle(0.0);
        }
        (gap, center, facing)
    }
    pub fn engage(enemy: &Rc<dyn ClientGameObject>, enemy_ship: &Rc<Ship>) {
        let ship = Self::player_ship();
        if (Self::behavior(&ship) != BehaviorType::Trail || enemy.get_id() != Self::target_id())
            && Self::can_order()
        {
            Self::set_last_order(Self::game_now());
            Self::set_target_id(enemy.get_id());
            Hud::target_object(Self::target_id(), 0);
            let trail = ShipAiTrailDirective::new();
            trail.target.set(Self::target_id());
            trail.distance.set(Self::TRAIL_DISTANCE);
            Self::set_directive(&ship, BehaviorType::Trail, Some(trail));
        }
        let distance = (enemy.get_position() - Self::player_object().get_position()).magnitude();
        let boost = distance > Self::BOOST_RANGE;
        if ship.any_thrusters_on() != boost && (!boost || ship.get_thrust_power_ratio() >= 1.0) {
            PlayerControls::set_afterburner(boost);
        }
        if distance < Self::FIRE_RANGE {
            Self::shoot(
                &ship,
                CombatRoute::aim_point(enemy_ship),
                enemy_ship.get_velocity() - ship.get_velocity(),
            );
        }
    }
    pub fn shoot(ship: &Rc<Ship>, point: Vector, velocity: Vector) {
        let mut aim = point;
        for gun in Self::guns(ship) {
            let mut time = 0.0;
            if gun.munition_archetype().seeker.get() == ArchetypeMunitionSeekerType::None
                && GunEquip::compute_time_to_target(
                    point - Self::player_object().get_position(),
                    velocity,
                    gun.gun_archetype().base.muzzle_velocity.get(),
                    &mut time,
                )
            {
                aim = point + velocity * time;
                break;
            }
        }
        TestDriver::set_gun_aim(Some(aim));
        CombatRoute::fire_at(ship, point, velocity);
    }
    pub fn nearest(
        kind: ObjectKind,
        range: f32,
        mut accepts: impl FnMut(&Rc<dyn ClientGameObject>) -> bool,
    ) -> Option<Rc<dyn ClientGameObject>> {
        let player = Space::get_player();
        let mut nearest = None;
        let mut nearest_distance = range;
        for object in Self::objects(kind) {
            let player = player.as_ref().expect("There is no player ship.");
            let distance = (object.get_position() - player.get_position()).magnitude();
            if !Self::same(&object, player) && distance < nearest_distance && accepts(&object) {
                nearest = Some(object);
                nearest_distance = distance;
            }
        }
        nearest
    }
    pub fn same(first: &Rc<dyn ClientGameObject>, second: &Rc<dyn ClientGameObject>) -> bool {
        std::ptr::addr_eq(Rc::as_ptr(first), Rc::as_ptr(second))
    }
    pub fn tractor(loot: &Rc<dyn ClientGameObject>) {
        if (loot.get_position() - Self::player_object().get_position()).magnitude()
            > Self::TRACTOR_RANGE
        {
            Self::order(loot.get_id(), UserCommand::ManeuverGoto, BehaviorType::Goto);
        } else if Self::can_order()
            && !Self::player_ship()
                .equipped_object_base()
                .equip_manager
                .find_first(EquipType::Tractor)
                .is_some_and(|tractor| tractor.is_active())
        {
            Self::set_last_order(Self::game_now());
            Hud::target_object(loot.get_id(), 0);
            KeyMap::send_event(UserCommand::TractorBeam, false);
        }
    }
    pub fn hull_point(target: &Rc<dyn ClientGameObject>, center: Vector) -> Option<Vector> {
        let object = Self::common_object(target).expect("The target has no common object.");
        let from = Self::player_object().get_position();
        let hit = [PhysicsSystemRayHit::new()];
        let radius = object.get_radius();
        Self::OFFSETS.iter().find_map(|&offset| {
            let through = center + offset * radius;
            let struck = object.game_object_base().physical.borrow().is_some()
                && PhysicsSystem::find_ray_intersect(
                    &object,
                    from,
                    through + (through - from),
                    &hit,
                ) > 0;
            struck.then(|| hit[0].position.get())
        })
    }
    pub fn fly_straight(point: Vector) {
        let to_point = point - Self::player_object().get_position();
        if Self::face(point) {
            if PlayerControls::get_throttle() != 1.0 {
                PlayerControls::set_throttle(1.0);
            }
        } else if Vector::dot(Self::forward(&Self::player_ship()), to_point)
            < Self::AHEAD * to_point.magnitude()
            && PlayerControls::get_throttle() != 0.0
        {
            PlayerControls::set_throttle(0.0);
        }
    }
    pub fn face(point: Vector) -> bool {
        let ship = Self::player_ship();
        let to_point = point - Self::player_object().get_position();
        if Vector::dot(Self::forward(&ship), to_point) > Self::FACING * to_point.magnitude() {
            return true;
        }
        if Self::can_order() {
            Self::set_last_order(Self::game_now());
            Self::cruise_off(&ship);
            CombatRoute::face_position(&ship, point, false);
        }
        false
    }
    pub fn fire_launchers(ship: &Rc<Ship>, point: Vector, disruptors: bool) -> (i32, i32) {
        let mut ammunition = 0;
        let mut fired = 0;
        for gun in Self::guns(ship) {
            let munition = gun.munition_archetype();
            let disruptor = munition.cruise_disruptor.get();
            let wanted = if disruptors {
                disruptor
            } else {
                munition.seeker.get() != ArchetypeMunitionSeekerType::None && !disruptor
            };
            if !wanted {
                continue;
            }
            if !gun.is_active() {
                WeaponGroups::toggle_equipment(&gun.equip_rc());
            }
            let target = ship
                .get_target()
                .and_then(|target| target.get_common_object())
                .and_then(|target| target.as_simple_object());
            gun.set_target(target.as_ref(), ship.sub_target.get());
            let rounds = gun.get_ammo_count();
            ammunition += rounds;
            Self::player_object().fire_weapons(
                &[gun.get_id()],
                1,
                Some(point),
                Player::client_id(),
            );
            if gun.get_ammo_count() < rounds {
                fired += 1;
            }
        }
        (fired, ammunition)
    }
    pub fn read_position(variable: &str) -> Option<Vector> {
        TestDriver::variable(variable).and_then(|text| Self::parse_position(&text))
    }
    pub fn parse_position(text: &str) -> Option<Vector> {
        let parts = text
            .split(',')
            .map(|part| part.trim().parse::<f32>().ok())
            .collect::<Option<Vec<_>>>()?;
        if let [x, y, z] = parts[..] {
            Some(Vector::new(x, y, z))
        } else {
            None
        }
    }
}
