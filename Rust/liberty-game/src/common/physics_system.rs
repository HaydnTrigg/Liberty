use crate::common::Asteroid;
use crate::common::Beam;
use crate::common::CounterMeasure;
use crate::common::DynamicAsteroid;
use crate::common::EquipmentObject;
use crate::common::GameMode;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::GameObjectPartInstance;
use crate::common::GameObjectSlotTrait;
use crate::common::Guided;
use crate::common::Hierarchy;
use crate::common::IRemotePhysicsSimulation;
use crate::common::Loot;
use crate::common::Mine;
use crate::common::ObjectId;
use crate::common::ObjectTypeSet;
use crate::common::PhysicsArchetype;
use crate::common::PhysicsArchetypePart;
use crate::common::RemotePhysicsController;
use crate::common::Ship;
use crate::common::SimpleObject;
use crate::common::Solar;
use crate::common::StarSystemPhysics;
use crate::common::SystemId;
use indexmap::IndexMap;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_engine::scene::JointType;
use liberty_physics::world::CollisionGroup;
use liberty_physics::world::IPhysicsControllerUser;
use liberty_physics::world::IPhysicsGolemUser;
use liberty_physics::world::IPhysicsObjectUser;
use liberty_physics::world::IPhysicsPhantomUser;
use liberty_physics::world::PhysicsBody;
use liberty_physics::world::PhysicsBodyParameters;
use liberty_physics::world::PhysicsCollisionState;
use liberty_physics::world::PhysicsController;
use liberty_physics::world::PhysicsGolem;
use liberty_physics::world::PhysicsGolemParameters;
use liberty_physics::world::PhysicsIntruder;
use liberty_physics::world::PhysicsPhantom;
use liberty_physics::world::PhysicsPhantomParameters;
use liberty_physics::world::PhysicsRayHit;
use liberty_physics::world::PhysicsShape;
use liberty_physics::world::PhysicsSurface;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::LogSeverity;
use liberty_platform::Settings;
use liberty_platform::clock;
use std::any::Any;
use std::cell::Cell;
use std::cell::OnceCell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub type CollisionFilter =
    Rc<dyn Fn(Option<&Rc<dyn GameObject>>, Option<&Rc<dyn GameObject>>) -> bool>;

thread_local! {
    static PHYSICS_SYSTEM_ANOMALY_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI: Cell<f32> = const { Cell::new(0.9424779) };
    static PHYSICS_SYSTEM_ANOMALY_LIMITS_MAX_VELOCITY: Cell<f32> = const { Cell::new(1000.0) };
    static PHYSICS_SYSTEM_BULLET_LENGTH_FUDGE: Cell<f32> = const { Cell::new(0.0) };
    static PHYSICS_SYSTEM_DEFAULT_ANGULAR_DAMPING: Cell<Vector> = const { Cell::new(Vector::new(2.0, 2.0, 2.0)) };
    static PHYSICS_SYSTEM_DEFAULT_LINEAR_DAMPING: Cell<f32> = const { Cell::new(1.0) };
    static PHYSICS_SYSTEM_GOLEM_ANGULAR_DAMP_FACTOR: Cell<f32> = const { Cell::new(1.0) };
    static PHYSICS_SYSTEM_GOLEM_CHILD_ANGULAR_DAMPING: Cell<Vector> = const { Cell::new(Vector::new(1.0, 1.0, 1.0)) };
    static PHYSICS_SYSTEM_GOLEM_CHILD_LINEAR_DAMPING: Cell<f32> = const { Cell::new(1.0) };
    static PHYSICS_SYSTEM_GOLEM_CHILD_MASS: Cell<f32> = const { Cell::new(100000.0) };
    static PHYSICS_SYSTEM_GOLEM_DAMP_FACTOR: Cell<f32> = const { Cell::new(1.0) };
    static PHYSICS_SYSTEM_GOLEM_DELTA_ORIENTATION: Cell<f32> = const { Cell::new(1.5707964) };
    static PHYSICS_SYSTEM_GOLEM_FORCE_FACTOR: Cell<f32> = const { Cell::new(0.8) };
    static PHYSICS_SYSTEM_GOLEM_MAX_DELTA_POSITION: Cell<f32> = const { Cell::new(10.0) };
    static PHYSICS_SYSTEM_GOLEM_MAX_TORQUE: Cell<f32> = const { Cell::new(1.0e12) };
    static PHYSICS_SYSTEM_GOLEM_MAX_TRANSLATION_FORCE: Cell<Vector> = const { Cell::new(Vector::new(1.0e12, 1.0e12, 1.0e12)) };
    static PHYSICS_SYSTEM_GOLEM_TORQUE_FACTOR: Cell<f32> = const { Cell::new(0.8) };
    static PHYSICS_SYSTEM_MATERIAL_ELASTICITY: Cell<f64> = const { Cell::new(0.9) };
    static PHYSICS_SYSTEM_MATERIAL_FRICTION: Cell<f64> = const { Cell::new(0.1) };
    static PHYSICS_SYSTEM_MAX_SPAWNED_MIN_DISTANCE_COUNT: Cell<i32> = const { Cell::new(100) };
    static PHYSICS_SYSTEM_MIN_TIME_BETWEEN_COLLISIONS: Cell<f64> = const { Cell::new(0.5) };
    static PHYSICS_SYSTEM_PHYSICAL_SIMULATION_RATE: Cell<f32> = const { Cell::new(16.0) };
    static PHYSICS_SYSTEM_REMOTE_CONTROL_MAX_DELTA_ORIENTATION: Cell<f32> = const { Cell::new(5.0) };
    static PHYSICS_SYSTEM_REMOTE_CONTROL_MAX_DELTA_POSITION: Cell<f32> = const { Cell::new(50.0) };
    static PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MAX_DISTANCE_INTRA: Cell<f32> = const { Cell::new(50.0) };
    static PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MAX_DISTANCE_WORLD: Cell<f32> = const { Cell::new(1000.0) };
    static PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MAX_RADIUS_INTRA: Cell<f32> = const { Cell::new(0.9) };
    static PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MAX_RADIUS_WORLD: Cell<f32> = const { Cell::new(5.0) };
    static PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MIN_DISTANCE_INTRA: Cell<f32> = const { Cell::new(5.0) };
    static PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MIN_DISTANCE_WORLD: Cell<f32> = const { Cell::new(100.0) };
    static PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MIN_SECONDS_INTRA: Cell<f32> = Cell::new(PhysicsSystem::RANGE_MANAGER_LOOK_AHEAD_MIN_STEPS / 16.0);
    static PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MIN_SECONDS_WORLD: Cell<f32> = Cell::new(PhysicsSystem::RANGE_MANAGER_LOOK_AHEAD_MIN_STEPS / 16.0);
    static PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_TIME_INTRA: Cell<f32> = const { Cell::new(0.5) };
    static PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_TIME_WORLD: Cell<f32> = const { Cell::new(1.0) };
    static PHYSICS_SYSTEM_COLLISION_FILTER: RefCell<Option<CollisionFilter>> = RefCell::new(Default::default());
    static PHYSICS_SYSTEM_ASTEROID_GROUP: Cell<CollisionGroup> = const { Cell::new(CollisionGroup::new(0x40000001)) };
    static PHYSICS_SYSTEM_DYNAMIC_ASTEROID_GROUP: Cell<CollisionGroup> = const { Cell::new(CollisionGroup::new(0x40000002)) };
    static PHYSICS_SYSTEM_PROFILE: RefCell<Rc<PhysicsSystemUpdateProfile>> = RefCell::new(PhysicsSystem::initial_profile());
    static PHYSICS_SYSTEM_SYSTEMS: RefCell<IndexMap<SystemId, Rc<StarSystemPhysics>>> = RefCell::new(Default::default());
    static PHYSICS_SYSTEM_INTRUDERS: RefCell<Vec<PhysicsIntruder>> = RefCell::new(vec![PhysicsIntruder::default(); 16]);
}

pub struct PhysicsSystem;

impl PhysicsSystem {
    pub fn anomaly_limits_max_angular_velocity_per_psi() -> f32 {
        PHYSICS_SYSTEM_ANOMALY_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI.with(Cell::get)
    }
    pub fn set_anomaly_limits_max_angular_velocity_per_psi(value: f32) {
        PHYSICS_SYSTEM_ANOMALY_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI.with(|cell| cell.set(value));
    }
    pub fn anomaly_limits_max_velocity() -> f32 {
        PHYSICS_SYSTEM_ANOMALY_LIMITS_MAX_VELOCITY.with(Cell::get)
    }
    pub fn set_anomaly_limits_max_velocity(value: f32) {
        PHYSICS_SYSTEM_ANOMALY_LIMITS_MAX_VELOCITY.with(|cell| cell.set(value));
    }
    pub fn bullet_length_fudge() -> f32 {
        PHYSICS_SYSTEM_BULLET_LENGTH_FUDGE.with(Cell::get)
    }
    pub fn set_bullet_length_fudge(value: f32) {
        PHYSICS_SYSTEM_BULLET_LENGTH_FUDGE.with(|cell| cell.set(value));
    }
    pub fn default_angular_damping() -> Vector {
        PHYSICS_SYSTEM_DEFAULT_ANGULAR_DAMPING.with(Cell::get)
    }
    pub fn set_default_angular_damping(value: Vector) {
        PHYSICS_SYSTEM_DEFAULT_ANGULAR_DAMPING.with(|cell| cell.set(value));
    }
    pub fn default_linear_damping() -> f32 {
        PHYSICS_SYSTEM_DEFAULT_LINEAR_DAMPING.with(Cell::get)
    }
    pub fn set_default_linear_damping(value: f32) {
        PHYSICS_SYSTEM_DEFAULT_LINEAR_DAMPING.with(|cell| cell.set(value));
    }
    pub fn golem_angular_damp_factor() -> f32 {
        PHYSICS_SYSTEM_GOLEM_ANGULAR_DAMP_FACTOR.with(Cell::get)
    }
    pub fn set_golem_angular_damp_factor(value: f32) {
        PHYSICS_SYSTEM_GOLEM_ANGULAR_DAMP_FACTOR.with(|cell| cell.set(value));
    }
    pub fn golem_child_angular_damping() -> Vector {
        PHYSICS_SYSTEM_GOLEM_CHILD_ANGULAR_DAMPING.with(Cell::get)
    }
    pub fn set_golem_child_angular_damping(value: Vector) {
        PHYSICS_SYSTEM_GOLEM_CHILD_ANGULAR_DAMPING.with(|cell| cell.set(value));
    }
    pub fn golem_child_linear_damping() -> f32 {
        PHYSICS_SYSTEM_GOLEM_CHILD_LINEAR_DAMPING.with(Cell::get)
    }
    pub fn set_golem_child_linear_damping(value: f32) {
        PHYSICS_SYSTEM_GOLEM_CHILD_LINEAR_DAMPING.with(|cell| cell.set(value));
    }
    pub fn golem_child_mass() -> f32 {
        PHYSICS_SYSTEM_GOLEM_CHILD_MASS.with(Cell::get)
    }
    pub fn set_golem_child_mass(value: f32) {
        PHYSICS_SYSTEM_GOLEM_CHILD_MASS.with(|cell| cell.set(value));
    }
    pub fn golem_damp_factor() -> f32 {
        PHYSICS_SYSTEM_GOLEM_DAMP_FACTOR.with(Cell::get)
    }
    pub fn set_golem_damp_factor(value: f32) {
        PHYSICS_SYSTEM_GOLEM_DAMP_FACTOR.with(|cell| cell.set(value));
    }
    pub fn golem_delta_orientation() -> f32 {
        PHYSICS_SYSTEM_GOLEM_DELTA_ORIENTATION.with(Cell::get)
    }
    pub fn set_golem_delta_orientation(value: f32) {
        PHYSICS_SYSTEM_GOLEM_DELTA_ORIENTATION.with(|cell| cell.set(value));
    }
    pub fn golem_force_factor() -> f32 {
        PHYSICS_SYSTEM_GOLEM_FORCE_FACTOR.with(Cell::get)
    }
    pub fn set_golem_force_factor(value: f32) {
        PHYSICS_SYSTEM_GOLEM_FORCE_FACTOR.with(|cell| cell.set(value));
    }
    pub fn golem_max_delta_position() -> f32 {
        PHYSICS_SYSTEM_GOLEM_MAX_DELTA_POSITION.with(Cell::get)
    }
    pub fn set_golem_max_delta_position(value: f32) {
        PHYSICS_SYSTEM_GOLEM_MAX_DELTA_POSITION.with(|cell| cell.set(value));
    }
    pub fn golem_max_torque() -> f32 {
        PHYSICS_SYSTEM_GOLEM_MAX_TORQUE.with(Cell::get)
    }
    pub fn set_golem_max_torque(value: f32) {
        PHYSICS_SYSTEM_GOLEM_MAX_TORQUE.with(|cell| cell.set(value));
    }
    pub fn golem_max_translation_force() -> Vector {
        PHYSICS_SYSTEM_GOLEM_MAX_TRANSLATION_FORCE.with(Cell::get)
    }
    pub fn set_golem_max_translation_force(value: Vector) {
        PHYSICS_SYSTEM_GOLEM_MAX_TRANSLATION_FORCE.with(|cell| cell.set(value));
    }
    pub fn golem_torque_factor() -> f32 {
        PHYSICS_SYSTEM_GOLEM_TORQUE_FACTOR.with(Cell::get)
    }
    pub fn set_golem_torque_factor(value: f32) {
        PHYSICS_SYSTEM_GOLEM_TORQUE_FACTOR.with(|cell| cell.set(value));
    }
    pub fn material_elasticity() -> f64 {
        PHYSICS_SYSTEM_MATERIAL_ELASTICITY.with(Cell::get)
    }
    pub fn set_material_elasticity(value: f64) {
        PHYSICS_SYSTEM_MATERIAL_ELASTICITY.with(|cell| cell.set(value));
    }
    pub fn material_friction() -> f64 {
        PHYSICS_SYSTEM_MATERIAL_FRICTION.with(Cell::get)
    }
    pub fn set_material_friction(value: f64) {
        PHYSICS_SYSTEM_MATERIAL_FRICTION.with(|cell| cell.set(value));
    }
    pub fn max_spawned_min_distance_count() -> i32 {
        PHYSICS_SYSTEM_MAX_SPAWNED_MIN_DISTANCE_COUNT.with(Cell::get)
    }
    pub fn set_max_spawned_min_distance_count(value: i32) {
        PHYSICS_SYSTEM_MAX_SPAWNED_MIN_DISTANCE_COUNT.with(|cell| cell.set(value));
    }
    pub fn min_time_between_collisions() -> f64 {
        PHYSICS_SYSTEM_MIN_TIME_BETWEEN_COLLISIONS.with(Cell::get)
    }
    pub fn set_min_time_between_collisions(value: f64) {
        PHYSICS_SYSTEM_MIN_TIME_BETWEEN_COLLISIONS.with(|cell| cell.set(value));
    }
    pub fn physical_simulation_rate() -> f32 {
        PHYSICS_SYSTEM_PHYSICAL_SIMULATION_RATE.with(Cell::get)
    }
    pub fn set_physical_simulation_rate(value: f32) {
        PHYSICS_SYSTEM_PHYSICAL_SIMULATION_RATE.with(|cell| cell.set(value));
    }
    pub fn remote_control_max_delta_orientation() -> f32 {
        PHYSICS_SYSTEM_REMOTE_CONTROL_MAX_DELTA_ORIENTATION.with(Cell::get)
    }
    pub fn set_remote_control_max_delta_orientation(value: f32) {
        PHYSICS_SYSTEM_REMOTE_CONTROL_MAX_DELTA_ORIENTATION.with(|cell| cell.set(value));
    }
    pub fn remote_control_max_delta_position() -> f32 {
        PHYSICS_SYSTEM_REMOTE_CONTROL_MAX_DELTA_POSITION.with(Cell::get)
    }
    pub fn set_remote_control_max_delta_position(value: f32) {
        PHYSICS_SYSTEM_REMOTE_CONTROL_MAX_DELTA_POSITION.with(|cell| cell.set(value));
    }
    pub fn range_manager_look_ahead_max_distance_intra() -> f32 {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MAX_DISTANCE_INTRA.with(Cell::get)
    }
    pub fn set_range_manager_look_ahead_max_distance_intra(value: f32) {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MAX_DISTANCE_INTRA.with(|cell| cell.set(value));
    }
    pub fn range_manager_look_ahead_max_distance_world() -> f32 {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MAX_DISTANCE_WORLD.with(Cell::get)
    }
    pub fn set_range_manager_look_ahead_max_distance_world(value: f32) {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MAX_DISTANCE_WORLD.with(|cell| cell.set(value));
    }
    pub fn range_manager_look_ahead_max_radius_intra() -> f32 {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MAX_RADIUS_INTRA.with(Cell::get)
    }
    pub fn set_range_manager_look_ahead_max_radius_intra(value: f32) {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MAX_RADIUS_INTRA.with(|cell| cell.set(value));
    }
    pub fn range_manager_look_ahead_max_radius_world() -> f32 {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MAX_RADIUS_WORLD.with(Cell::get)
    }
    pub fn set_range_manager_look_ahead_max_radius_world(value: f32) {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MAX_RADIUS_WORLD.with(|cell| cell.set(value));
    }
    pub fn range_manager_look_ahead_min_distance_intra() -> f32 {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MIN_DISTANCE_INTRA.with(Cell::get)
    }
    pub fn set_range_manager_look_ahead_min_distance_intra(value: f32) {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MIN_DISTANCE_INTRA.with(|cell| cell.set(value));
    }
    pub fn range_manager_look_ahead_min_distance_world() -> f32 {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MIN_DISTANCE_WORLD.with(Cell::get)
    }
    pub fn set_range_manager_look_ahead_min_distance_world(value: f32) {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MIN_DISTANCE_WORLD.with(|cell| cell.set(value));
    }
    const RANGE_MANAGER_LOOK_AHEAD_MIN_STEPS: f32 = 2.1;
    pub fn range_manager_look_ahead_min_seconds_intra() -> f32 {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MIN_SECONDS_INTRA.with(Cell::get)
    }
    pub fn set_range_manager_look_ahead_min_seconds_intra(value: f32) {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MIN_SECONDS_INTRA.with(|cell| cell.set(value));
    }
    pub fn range_manager_look_ahead_min_seconds_world() -> f32 {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MIN_SECONDS_WORLD.with(Cell::get)
    }
    pub fn set_range_manager_look_ahead_min_seconds_world(value: f32) {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_MIN_SECONDS_WORLD.with(|cell| cell.set(value));
    }
    pub fn range_manager_look_ahead_time_intra() -> f32 {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_TIME_INTRA.with(Cell::get)
    }
    pub fn set_range_manager_look_ahead_time_intra(value: f32) {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_TIME_INTRA.with(|cell| cell.set(value));
    }
    pub fn range_manager_look_ahead_time_world() -> f32 {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_TIME_WORLD.with(Cell::get)
    }
    pub fn set_range_manager_look_ahead_time_world(value: f32) {
        PHYSICS_SYSTEM_RANGE_MANAGER_LOOK_AHEAD_TIME_WORLD.with(|cell| cell.set(value));
    }
    pub fn with_collision_filter<R>(f: impl FnOnce(&RefCell<Option<CollisionFilter>>) -> R) -> R {
        PHYSICS_SYSTEM_COLLISION_FILTER.with(f)
    }
    pub fn asteroid_group() -> CollisionGroup {
        PHYSICS_SYSTEM_ASTEROID_GROUP.with(Cell::get)
    }
    pub fn set_asteroid_group(value: CollisionGroup) {
        PHYSICS_SYSTEM_ASTEROID_GROUP.with(|cell| cell.set(value));
    }
    pub fn dynamic_asteroid_group() -> CollisionGroup {
        PHYSICS_SYSTEM_DYNAMIC_ASTEROID_GROUP.with(Cell::get)
    }
    pub fn set_dynamic_asteroid_group(value: CollisionGroup) {
        PHYSICS_SYSTEM_DYNAMIC_ASTEROID_GROUP.with(|cell| cell.set(value));
    }
    fn initial_profile() -> Rc<PhysicsSystemUpdateProfile> {
        PhysicsSystemUpdateProfile::new()
    }
    pub fn with_profile<R>(f: impl FnOnce(&RefCell<Rc<PhysicsSystemUpdateProfile>>) -> R) -> R {
        PHYSICS_SYSTEM_PROFILE.with(f)
    }
    pub fn with_systems<R>(
        f: impl FnOnce(&RefCell<IndexMap<SystemId, Rc<StarSystemPhysics>>>) -> R,
    ) -> R {
        PHYSICS_SYSTEM_SYSTEMS.with(f)
    }
    fn with_intruders<R>(f: impl FnOnce(&RefCell<Vec<PhysicsIntruder>>) -> R) -> R {
        PHYSICS_SYSTEM_INTRUDERS.with(f)
    }
    pub fn game_object_of_user(user: &Rc<dyn IPhysicsObjectUser>) -> Option<Rc<dyn GameObject>> {
        let any: Rc<dyn Any> = user.clone();
        let any = match any.downcast::<Ship>() {
            Ok(value) => return Some(value),
            Err(any) => any,
        };
        let any = match any.downcast::<Solar>() {
            Ok(value) => return Some(value),
            Err(any) => any,
        };
        let any = match any.downcast::<Beam>() {
            Ok(value) => return Some(value),
            Err(any) => any,
        };
        let any = match any.downcast::<Guided>() {
            Ok(value) => return Some(value),
            Err(any) => any,
        };
        let any = match any.downcast::<Mine>() {
            Ok(value) => return Some(value),
            Err(any) => any,
        };
        let any = match any.downcast::<CounterMeasure>() {
            Ok(value) => return Some(value),
            Err(any) => any,
        };
        let any = match any.downcast::<Loot>() {
            Ok(value) => return Some(value),
            Err(any) => any,
        };
        let any = match any.downcast::<Asteroid>() {
            Ok(value) => return Some(value),
            Err(any) => any,
        };
        let any = match any.downcast::<DynamicAsteroid>() {
            Ok(value) => return Some(value),
            Err(any) => any,
        };
        let any = match any.downcast::<EquipmentObject>() {
            Ok(value) => return Some(value),
            Err(any) => any,
        };
        match any.downcast::<GameObjectBase>() {
            Ok(value) => Some(value),
            Err(_) => None,
        }
    }
    fn cast_game_object(user: Option<&Rc<dyn IPhysicsObjectUser>>) -> Option<Rc<dyn GameObject>> {
        user.map(|user| {
            Self::game_object_of_user(user)
                .unwrap_or_else(|| panic!("Unable to cast the physics user to GameObject."))
        })
    }
    fn same_object(left: Option<&Rc<dyn GameObject>>, right: Option<&Rc<dyn GameObject>>) -> bool {
        match (left, right) {
            (Some(left), Some(right)) => Rc::ptr_eq(left, right),
            (None, None) => true,
            _ => false,
        }
    }
    fn instance_of(object: &Rc<dyn GameObject>) -> Option<Rc<EngineInstance>> {
        object.engine_object_base().instance.borrow().clone()
    }
    fn physical_of(object: &Rc<dyn GameObject>) -> Option<Rc<PhysicsBody>> {
        object.game_object_base().physical.borrow().clone()
    }
    fn take_controller(object: &Rc<dyn GameObject>) {
        let controller = object.game_object_base().controller.borrow().clone();
        if let Some(controller) = controller {
            controller.delete();
        }
        *object.game_object_base().controller.borrow_mut() = None;
    }
    pub fn get_mass(object: &Rc<dyn GameObject>) -> f32 {
        object.required_physical().mass()
    }
    pub fn get_moment_of_inertia(object: &Rc<dyn GameObject>) -> Vector {
        object.required_physical().inertia()
    }
    pub fn get_bounding_radius(
        object: &Rc<dyn GameObject>,
        children: bool,
        center: &mut Vector,
    ) -> f32 {
        Self::bounding_radius(object, children, true, center)
    }
    pub fn get_center_of_mass(object: &Rc<dyn GameObject>) -> Vector {
        let multipart = object.game_object_base().multipart.borrow().clone();
        object
            .required_physical()
            .center_of_mass(multipart.as_ref())
    }
    pub fn detach(object: &Rc<dyn GameObject>, parameters: &Rc<PhysicsSystemDetachParameters>) {
        let anim_technique = object.game_object_base().anim_technique.get();
        if anim_technique == GameObjectBase::ANIM_ATTACHED as u32 {
            let mut states: Vec<Rc<PhysicsSystemSavedCollisionState>> = Vec::new();
            Self::detach_children_below(
                Self::instance_of(object).as_ref(),
                Some(object),
                &mut states,
            );
            Self::detach_one(object, parameters);
            Self::attach_children(object, object);
            Self::restore_collision_states(&states);
        } else if anim_technique == GameObjectBase::ANIM_GOLEM as u32 {
            Self::take_controller(object);
        }

        object
            .game_object_base()
            .anim_technique
            .set(GameObjectBase::ANIM_OWN_OBJECT as u32);
    }
    pub fn attach_children(root: &Rc<dyn GameObject>, object: &Rc<dyn GameObject>) {
        Self::attach_children_below(Self::instance_of(object).as_ref(), root, Some(object));
    }
    pub fn attach(root: &Rc<dyn GameObject>, object: &Rc<dyn GameObject>) {
        let mut states: Vec<Rc<PhysicsSystemSavedCollisionState>> = Vec::new();
        Self::detach_children_below(
            Self::instance_of(object).as_ref(),
            Some(object),
            &mut states,
        );
        Self::attach_one(root, object);
        Self::attach_children(root, object);
        Self::restore_collision_states(&states);
    }
    pub fn get_collision_group(object: &Rc<dyn GameObject>) -> CollisionGroup {
        object.required_physical().group()
    }
    pub fn set_collision_group(object: &Rc<dyn GameObject>, group: CollisionGroup) {
        object.required_physical().set_group(group);
    }
    pub fn collision_group_of(id: ObjectId) -> CollisionGroup {
        CollisionGroup::new(id.value)
    }
    pub fn beam_with_children(
        object: &Rc<dyn GameObject>,
        position: Vector,
        orientation: Matrix3,
        optimize: bool,
    ) {
        let transform = Transform::new(orientation, position);
        let inverse = object.get_transform().inverse();

        Self::beam_one(object, transform, optimize);
        Self::beam_children_below(
            Some(object),
            Self::instance_of(object).as_ref(),
            transform,
            inverse,
            optimize,
        );
    }
    pub fn deactivate_physics(object: &Rc<dyn GameObject>) {
        Self::take_controller(object);
        let manager = object
            .game_object_base()
            .collision_state_manager
            .borrow()
            .clone();
        if let Some(manager) = manager {
            manager.delete();
        }
        *object
            .game_object_base()
            .collision_state_manager
            .borrow_mut() = None;

        if let Some(physical) = Self::physical_of(object) {
            *object.game_object_base().physical.borrow_mut() = None;
            object.game_object_base().system.set(SystemId::none());
            physical.dispose();
        }

        *object.game_object_base().multipart.borrow_mut() = None;
    }
    pub fn get_damping(object: &Rc<dyn GameObject>, linear: &mut f32, angular: &mut Vector) {
        let (linear_damping, angular_damping) = object.required_physical().get_damping();
        *linear = linear_damping;
        *angular = angular_damping;
    }
    pub fn set_damping(object: &Rc<dyn GameObject>, linear: f32, angular: Vector) {
        object.required_physical().set_damping(linear, &angular);
    }
    pub fn wakeup(object: &Rc<dyn GameObject>) {
        object.required_physical().ensure_in_simulation();
    }
    pub fn add_impulse_at_point(object: &Rc<dyn GameObject>, impulse: Vector, point: Vector) {
        object.required_physical().push_at_point(&impulse, &point);
    }
    pub fn linear_impulse(object: &Rc<dyn GameObject>, impulse: Vector, factor: f32) {
        object.required_physical().center_push(&impulse, factor);
    }
    pub fn add_to_velocity(object: &Rc<dyn GameObject>, velocity: Vector) {
        object.required_physical().add_velocity(&velocity);
    }
    pub fn add_core_velocity(object: &Rc<dyn GameObject>, velocity: Vector) {
        object.required_physical().add_core_velocity(&velocity);
    }
    pub fn add_to_local_angular_velocity(object: &Rc<dyn GameObject>, velocity: Vector) {
        object
            .required_physical()
            .add_rotation_speed_core_space(&velocity);
    }
    pub fn get_local_angular_velocity(object: &Rc<dyn GameObject>) -> Vector {
        object.required_physical().rotation_speed_core_space()
    }
    pub fn get_velocity(object: &Rc<dyn GameObject>) -> Vector {
        if !GameMode::is_single_player() {
            let controller = object.game_object_base().controller.borrow().clone();
            if let Some(controller) = controller {
                let any: Rc<dyn Any> = controller;
                if let Ok(remote) = any.downcast::<RemotePhysicsController>() {
                    return remote.simulation_state.predicted_velocity.get();
                }
            }
        }

        match Self::physical_of(object) {
            None => Vector::new(0.0, 0.0, 0.0),
            Some(physical) => physical.velocity(),
        }
    }
    pub fn get_collision_state(object: &Rc<dyn GameObject>) -> bool {
        if Self::physical_of(object).is_some() {
            return object
                .required_collision_state_manager()
                .get_desired_collision_state();
        }
        false
    }
    pub fn set_collision_state(object: &Rc<dyn GameObject>, enable: bool) {
        if Self::physical_of(object).is_some() {
            object
                .required_collision_state_manager()
                .enable_collisions(enable, true);
        }
    }
    pub fn begin_remote_control(
        simple: &Rc<dyn SimpleObject>,
        position: Vector,
        velocity: Vector,
        orientation: Quaternion,
    ) {
        let golem_parameters = PhysicsGolemParameters {
            force_factor: 1.0,
            damp_factor: 1.0,
            torque_factor: 1.0,
            angular_damp_factor: 1.0,
            max_force: Vector::new(1.0e12, 1.0e12, 1.0e12),
            max_torque: 1.0e12,
            max_delta_position: Self::remote_control_max_delta_position(),
            max_delta_orientation: Self::remote_control_max_delta_orientation(),
            remote: true,
        };
        let controller = RemotePhysicsController::new(
            &simple.required_physical(),
            golem_parameters,
            position,
            velocity,
            orientation,
        );
        *simple.game_object_base().controller.borrow_mut() = Some(controller);
    }
    pub fn update_remote_control(
        simple: &Rc<dyn SimpleObject>,
        position: Vector,
        orientation: Quaternion,
        time: f64,
    ) {
        let controller = simple.game_object_base().controller.borrow().clone();
        if let Some(controller) = controller {
            let any: Rc<dyn Any> = controller;
            let remote = any
                .downcast::<RemotePhysicsController>()
                .unwrap_or_else(|_| {
                    panic!("Unable to cast the controller to RemotePhysicsController.")
                });
            remote.remote_update(position, orientation, time);
        }
    }
    pub fn end_remote_control(simple: &Rc<dyn SimpleObject>) {
        let controller = simple.game_object_base().controller.borrow().clone();
        if let Some(controller) = controller {
            controller.delete();
            *simple.game_object_base().controller.borrow_mut() = None;
        }
    }
    pub fn get_own_body_radius(object: &Rc<dyn GameObject>, radius: &mut f32) {
        let Some(physical) = Self::physical_of(object) else {
            return;
        };

        let multipart = object.game_object_base().multipart.borrow().clone();
        if let Some(own) = physical.own_radius(multipart.as_ref()) {
            *radius = own;
        }
    }
    pub fn bounding_radius(
        object: &Rc<dyn GameObject>,
        children: bool,
        attached: bool,
        center: &mut Vector,
    ) -> f32 {
        let mut radius = 0.0;
        let mut own = false;

        let anim_technique = object.game_object_base().anim_technique.get();
        if anim_technique == GameObjectBase::ANIM_OWN_OBJECT as u32 {
            if object.game_object_base().phantoms.borrow().is_empty() {
                radius = object.required_physical().geometry_radius();
            } else {
                PhysicsSystem::get_own_body_radius(object, &mut radius);
                own = true;
            }
        } else if anim_technique == GameObjectBase::ANIM_GOLEM as u32 {
            if children {
                radius = object.required_physical().geometry_radius();
            }
        } else if anim_technique == GameObjectBase::ANIM_ATTACHED as u32 {
            if attached {
                PhysicsSystem::get_own_body_radius(object, &mut radius);
                own = true;
            }
        } else {
            Log::error(
                "PhysicsSystem.CreateParameters.BoundingRadius: unknown animation technique!",
            );
        }

        *center = PhysicsSystem::get_center_of_mass(object);
        if !children && !own {
            return radius;
        }

        let children_radius = Self::children_bounding_radius(
            *center,
            Some(object),
            Self::instance_of(object).as_ref(),
            children,
            own,
        );
        if children_radius > radius {
            children_radius
        } else {
            radius
        }
    }
    pub fn children_bounding_radius(
        center: Vector,
        owner: Option<&Rc<dyn GameObject>>,
        instance: Option<&Rc<EngineInstance>>,
        children: bool,
        attached: bool,
    ) -> f32 {
        let mut radius = 0.0;

        let Some(instance) = instance else {
            return radius;
        };

        for child in instance.children() {
            let object = Hierarchy::require_object(Some(&child));

            let reach = if !Self::same_object(Some(&object), owner) {
                let mut child_center = Vector::default();
                let child_radius =
                    PhysicsSystem::bounding_radius(&object, children, attached, &mut child_center);
                child_radius + (child_center - center).magnitude()
            } else {
                Self::children_bounding_radius(center, owner, Some(&child), children, attached)
            };

            if reach > radius {
                radius = reach;
            }
        }

        radius
    }
    pub fn detach_one(object: &Rc<dyn GameObject>, parameters: &Rc<PhysicsSystemDetachParameters>) {
        if let Some(physical) = Self::physical_of(object) {
            let mut body = PhysicsBodyParameters {
                group: parameters.collision_group.get(),
                mass: parameters.mass.get(),
                linear_damping: parameters.linear_damping.get(),
                angular_damping: parameters.angular_damping.get(),
                ..Default::default()
            };
            if parameters.has_inertia.get() {
                body.has_inertia = true;
                body.inertia = parameters.inertia.get();
            }
            physical.detach(&body);
        }

        object
            .game_object_base()
            .anim_technique
            .set(GameObjectBase::ANIM_OWN_OBJECT as u32);
    }
    pub fn detach_children_below(
        instance: Option<&Rc<EngineInstance>>,
        owner: Option<&Rc<dyn GameObject>>,
        states: &mut Vec<Rc<PhysicsSystemSavedCollisionState>>,
    ) {
        let Some(instance) = instance else {
            return;
        };

        for child in instance.children() {
            let object = child.owner();

            match object {
                Some(object) if !Self::same_object(Some(&object), owner) => {
                    states.push(PhysicsSystemSavedCollisionState::new(
                        object.clone(),
                        PhysicsSystem::get_collision_state(&object),
                    ));
                    PhysicsSystem::set_collision_state(&object, false);
                    PhysicsSystem::detach_one(&object, &PhysicsSystemDetachParameters::new());
                    Self::detach_children_below(Some(&child), Some(&object), states);
                }
                _ => {
                    Self::detach_children_below(Some(&child), owner, states);
                }
            }
        }
    }
    pub fn restore_collision_states(states: &[Rc<PhysicsSystemSavedCollisionState>]) {
        for state in states {
            PhysicsSystem::set_collision_state(&state.object, state.enabled);
        }
    }
    pub fn attach_one(root: &Rc<dyn GameObject>, object: &Rc<dyn GameObject>) {
        if let (Some(root_physical), Some(physical)) =
            (Self::physical_of(root), Self::physical_of(object))
        {
            root_physical.attach(&physical, -1.0, true);
            object
                .game_object_base()
                .anim_technique
                .set(GameObjectBase::ANIM_ATTACHED as u32);
        }
    }
    pub fn attach_children_below(
        instance: Option<&Rc<EngineInstance>>,
        root: &Rc<dyn GameObject>,
        owner: Option<&Rc<dyn GameObject>>,
    ) {
        let Some(instance) = instance else {
            return;
        };

        for child in instance.children() {
            let object = child.owner();

            match object {
                Some(object) if !Self::same_object(Some(&object), owner) => {
                    PhysicsSystem::attach_one(root, &object);
                    Self::attach_children_below(Some(&child), root, Some(&object));
                }
                _ => {
                    Self::attach_children_below(Some(&child), root, owner);
                }
            }
        }
    }
    pub fn beam_one(object: &Rc<dyn GameObject>, transform: Transform, optimize: bool) {
        let position = transform.translation;
        let rotation = Quaternion::from_matrix(transform.orientation);

        object
            .required_physical()
            .beam(&position, &rotation, optimize);
        let phantoms = object.game_object_base().phantoms.borrow().clone();
        if !phantoms.is_empty() {
            let inverse = object.get_orientation().transpose();

            for phantom in phantoms.iter() {
                let mut phantom_position = Vector::default();
                PhysicsSystem::get_phantom_position(Some(phantom), &mut phantom_position);
                PhysicsSystem::set_phantom_position(
                    Some(phantom),
                    transform * (inverse * (phantom_position - object.get_position())),
                );
            }
        }

        object.set_transform(transform);
        PhysicsSystem::update_joints(Self::instance_of(object).as_ref(), Some(object));
    }
    pub fn beam_children_below(
        object: Option<&Rc<dyn GameObject>>,
        instance: Option<&Rc<EngineInstance>>,
        transform: Transform,
        inverse: Transform,
        optimize: bool,
    ) {
        let Some(instance) = instance else {
            return;
        };

        for child in instance.children() {
            let child_object = Hierarchy::require_object(Some(&child));

            if Self::same_object(Some(&child_object), object) {
                Self::beam_children_below(object, Some(&child), transform, inverse, optimize);
                continue;
            }

            let new_transform = transform * (inverse * child_object.get_transform());

            let anim_technique = child_object.game_object_base().anim_technique.get();
            if anim_technique == GameObjectBase::ANIM_GOLEM as u32 {
                PhysicsSystem::beam_one(&child_object, new_transform, optimize);
            } else if anim_technique == GameObjectBase::ANIM_ATTACHED as u32 {
                child_object.set_transform(new_transform);
                PhysicsSystem::update_joints(Some(&child), Some(&child_object));
            } else {
                Log::error(
                    "Unknown animation technique in PhysicsSystem.SavedCollisionState.BeamChildrenBelow",
                );
            }

            Self::beam_children_below(
                Some(&child_object),
                Some(&child),
                transform,
                inverse,
                optimize,
            );
        }
    }
    pub fn is_profiling() -> bool {
        let profile = Self::with_profile(|cell| cell.borrow().clone());
        if profile.updates_per_report.get() < 0 {
            profile
                .updates_per_report
                .set(0.max(FloatConversion::double_to_int(Settings::number(
                    "Physics", "Profile", 0.0,
                ))));
            profile.ticks_per_second.set(Self::TICKS_PER_SECOND);
        }
        profile.updates_per_report.get() > 0
    }
    const TICKS_PER_SECOND: i64 = 1_000_000_000;
    pub fn timestamp() -> i64 {
        (clock::timestamp() * Self::TICKS_PER_SECOND as f64) as i64
    }
    pub fn record_update_time(started: i64) {
        let profile = Self::with_profile(|cell| cell.borrow().clone());
        let ended = Self::timestamp();
        let ticks = ended - started;
        profile.total_ticks.set(profile.total_ticks.get() + ticks);
        profile.window_ticks.set(profile.window_ticks.get() + ticks);
        profile
            .longest_ticks
            .set(if ticks > profile.longest_ticks.get() {
                ticks
            } else {
                profile.longest_ticks.get()
            });
        profile.updates.set(profile.updates.get() + 1);
        if profile.updates.get() % profile.updates_per_report.get() as i64 == 0 {
            let milliseconds_per_tick = 1000.0 / profile.ticks_per_second.get() as f64;
            let text = format!(
                "PhysicsSystem.Update: {} updates, {:.3} ms mean of the last {}, {:.3} ms mean, {:.3} ms longest",
                profile.updates.get(),
                profile.window_ticks.get() as f64 * milliseconds_per_tick
                    / profile.updates_per_report.get() as f64,
                profile.updates_per_report.get(),
                profile.total_ticks.get() as f64 * milliseconds_per_tick
                    / profile.updates.get() as f64,
                profile.longest_ticks.get() as f64 * milliseconds_per_tick
            );
            Log::write(LogSeverity::Notice, &text);
            profile.window_ticks.set(0);
        }
    }
    pub fn require_game_object(user: Option<&Rc<dyn IPhysicsObjectUser>>) -> Rc<dyn GameObject> {
        Self::cast_game_object(user)
            .unwrap_or_else(|| panic!("The physics object has no game object."))
    }
    pub fn apply_joint(transform: &mut Transform, child: &Rc<EngineInstance>) {
        let joint = Hierarchy::require_joint(Some(child));
        let orientation = transform.orientation;

        match joint.r#type {
            JointType::Revolute => {
                let mut angle = [0.0f32];
                child.get_joint_state(&mut angle);
                let angle = angle[0];

                let half_angle = angle * 0.5;
                let sine = (half_angle as f64).sin() as f32 / joint.axis.magnitude();
                let turn_vector = joint.axis * sine;
                let turn = Quaternion::new(
                    (half_angle as f64).cos() as f32,
                    turn_vector.x,
                    turn_vector.y,
                    turn_vector.z,
                );

                transform.orientation = transform.orientation
                    * (Matrix3::from_quaternion(turn) * joint.relative_orientation);
                transform.translation +=
                    orientation * joint.parent_point - transform.orientation * joint.child_point;
            }
            JointType::Fixed => {
                transform.orientation = transform.orientation * joint.relative_orientation;
                transform.translation += orientation * joint.child_point;
            }
            JointType::Prismatic => {
                let mut offset = [0.0f32];
                child.get_joint_state(&mut offset);
                let offset = offset[0];
                transform.orientation = transform.orientation * joint.relative_orientation;
                transform.translation += orientation * (joint.parent_point + joint.axis * offset)
                    - transform.orientation * joint.child_point;
            }
            _ => {}
        }
    }
    pub fn add_part(object: &Rc<dyn GameObject>, id: u32, instance: Option<Rc<EngineInstance>>) {
        let part = GameObjectPartInstance::new();
        part.part.set(id);
        *part.instance.borrow_mut() = instance;
        part.shield.set(false);
        object.game_object_base().parts.borrow_mut().push(part);
    }
    pub fn body_parameters(
        parameters: &Rc<PhysicsSystemCreateParameters>,
        inertia: bool,
    ) -> PhysicsBodyParameters {
        let mut body = PhysicsBodyParameters {
            group: parameters.collision_group.get(),
            mass: parameters.mass.get(),
            linear_damping: parameters.linear_damping.get(),
            angular_damping: parameters.angular_damping.get(),
            ..Default::default()
        };
        if inertia && parameters.has_inertia.get() {
            body.has_inertia = true;
            body.inertia = parameters.moment_of_inertia.get();
        }
        body
    }
    pub fn make_part_physical(
        object: &Rc<dyn GameObject>,
        part: Rc<PhysicsArchetypePart>,
        parameters: &Rc<PhysicsSystemCreateParameters>,
    ) {
        let Some(surface) = part.surface.borrow().clone() else {
            Log::error("MakePartPhysical: no surface for the part's archetype");
            return;
        };

        *object.game_object_base().surface_extents.borrow_mut() = Some(part);
        let user: Rc<dyn IPhysicsObjectUser> = object.clone();
        *object.game_object_base().multipart.borrow_mut() =
            Some(PhysicsShape::new(&surface, &user));
        *object
            .game_object_base()
            .collision_state_manager
            .borrow_mut() = Some(PhysicsSystemCollisionStateManager::new(object.clone()));

        let mut body = PhysicsSystem::body_parameters(parameters, true);
        body.unmovable = parameters.unmovable.get();
        body.mass_center_at_origin = !GameMode::is_single_player();

        let system_physics =
            Self::with_systems(|systems| systems.borrow().get(&parameters.system.get()).cloned());
        if let Some(system_physics) = system_physics {
            system_physics.create_polygon(object, body);
        } else {
            Log::error("Tried to create physics before the physics world was initialized.");
        }
    }
    pub fn setup_part_controller(
        object: &Rc<dyn GameObject>,
        parameters: &Rc<PhysicsSystemCreateParameters>,
    ) {
        let anim_technique = parameters.anim_technique.get();
        if anim_technique == GameObjectBase::ANIM_GOLEM {
            object
                .game_object_base()
                .anim_technique
                .set(GameObjectBase::ANIM_GOLEM as u32);
            let golem = PhysicsGolemParameters {
                force_factor: PhysicsSystem::golem_force_factor(),
                damp_factor: PhysicsSystem::golem_damp_factor(),
                torque_factor: PhysicsSystem::golem_torque_factor(),
                angular_damp_factor: PhysicsSystem::golem_angular_damp_factor(),
                max_force: PhysicsSystem::golem_max_translation_force(),
                max_torque: PhysicsSystem::golem_max_torque(),
                max_delta_position: PhysicsSystem::golem_max_delta_position(),
                max_delta_orientation: PhysicsSystem::golem_delta_orientation(),
                remote: false,
            };
            let controller: Rc<dyn PhysicsSystemObjectController> =
                PhysicsSystemObjectControllerBase::new_rc(&object.required_physical(), golem);
            *object.game_object_base().controller.borrow_mut() = Some(controller.clone());

            let position = object.get_position();
            let velocity = Vector::new(0.0, 0.0, 0.0);
            let orientation = Quaternion::from_matrix(object.get_orientation());
            controller
                .physics_system_object_controller_base()
                .golem()
                .set_target(&position, &velocity, &orientation);
        } else if anim_technique == GameObjectBase::ANIM_ATTACHED {
            object
                .game_object_base()
                .anim_technique
                .set(GameObjectBase::ANIM_ATTACHED as u32);
            Hierarchy::require_object(Some(&object.required_instance().root()))
                .required_physical()
                .attach(&object.required_physical(), -1.0, false);
        }
    }
    pub fn make_child_physical(
        object: Rc<dyn GameObject>,
        instance: &Rc<EngineInstance>,
        parameters: &Rc<PhysicsSystemCreateParameters>,
    ) {
        let name = instance.part_name();
        let id = name.crc;
        let part = object.get_archetype().get_physical_part(id);
        let owner: Rc<dyn GameObject>;

        match part {
            Some(part) if !part.fixed.get() => {
                owner = GameObjectBase::alloc(GameObjectClass::Object);
                owner.open(object.get_archetype());
                instance.set_handler(owner.clone());
                instance.set_owner(Some(owner.clone()));
                PhysicsSystem::add_part(&owner, id, Some(instance.clone()));
                PhysicsSystem::make_part_physical(&owner, part, parameters);
                PhysicsSystem::setup_part_controller(&owner, parameters);
            }
            _ => {
                instance.set_owner(Some(object.clone()));
                PhysicsSystem::add_part(&object, id, Some(instance.clone()));
                owner = object;
            }
        }

        for child in instance.children() {
            Self::make_child_physical(owner.clone(), &child, parameters);
        }
    }
    pub fn make_detached_part(
        parent: &Rc<dyn GameObject>,
        instance: &Rc<EngineInstance>,
        parameters: &Rc<PhysicsSystemDetachParameters>,
    ) -> Option<Rc<dyn GameObject>> {
        let object = GameObjectBase::alloc(GameObjectClass::Object);
        instance.set_handler(object.clone());
        object.open(parent.get_archetype());
        let name = instance.part_name();
        let part = parent
            .get_archetype()
            .get_physical_part(name.crc)
            .unwrap_or_else(PhysicsArchetype::get_default_part);
        *object.game_object_base().surface_extents.borrow_mut() = Some(part.clone());
        let surface = part
            .surface
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The part has no collision surface."));
        let user: Rc<dyn IPhysicsObjectUser> = object.clone();
        *object.game_object_base().multipart.borrow_mut() =
            Some(PhysicsShape::new(&surface, &user));
        let manager = PhysicsSystemCollisionStateManager::new(object.clone());
        *object
            .game_object_base()
            .collision_state_manager
            .borrow_mut() = Some(manager.clone());

        let mut body = PhysicsBodyParameters {
            mass: parameters.mass.get(),
            linear_damping: parameters.linear_damping.get(),
            angular_damping: parameters.angular_damping.get(),
            group: parameters.collision_group.get(),
            ..Default::default()
        };
        if parameters.has_inertia.get() {
            body.has_inertia = true;
            body.inertia = parameters.inertia.get();
        }

        let system_physics = Self::with_systems(|systems| {
            systems.borrow()[&parent.game_object_base().system.get()].clone()
        });
        system_physics.create_polygon(&object, body);
        instance.set_owner(Some(object.clone()));

        for child in instance.descendants() {
            if Self::same_object(child.owner().as_ref(), Some(parent)) {
                child.set_owner(Some(object.clone()));
            }
        }

        let parent_parts = parent.game_object_base().parts.borrow().clone();
        for moved in parent_parts.iter() {
            let moved_instance = moved.instance.borrow().clone();
            if Hierarchy::is_descendant(Some(instance), moved_instance.as_ref()) {
                let copy = GameObjectPartInstance::duplicate(moved);
                object.game_object_base().parts.borrow_mut().push(copy);
            }
        }
        parent
            .game_object_base()
            .parts
            .borrow_mut()
            .retain(|moved| {
                !Hierarchy::is_descendant(Some(instance), moved.instance.borrow().as_ref())
            });

        PhysicsSystem::attach_children(&object, &object);
        if PhysicsSystem::get_collision_state(parent) && Self::physical_of(&object).is_some() {
            manager.enable_collisions(true, true);
        }
        PhysicsSystem::add_to_velocity(&object, PhysicsSystem::get_velocity(parent));
        Some(object)
    }
    pub fn remake_bodies(
        object: &Rc<dyn GameObject>,
        parameters: &Rc<PhysicsSystemCreateParameters>,
        radius: f32,
    ) {
        let body = PhysicsSystem::body_parameters(parameters, true);

        let system =
            Self::with_systems(|systems| systems.borrow()[&parameters.system.get()].clone());
        if object.game_object_base().multipart.borrow().is_some() {
            system.create_polygon(object, body);
        } else {
            let physical = system.create_ball(
                object.get_position(),
                object.get_orientation(),
                radius,
                body,
                Some(object),
            );
            *object.game_object_base().physical.borrow_mut() = Some(physical);
            object.game_object_base().system.set(system.system_id);
        }

        let Some(instance) = Self::instance_of(object) else {
            return;
        };

        for child in instance.children() {
            Self::remake_child(object, &child, parameters);
        }
    }
    pub fn remake_child(
        owner: &Rc<dyn GameObject>,
        instance: &Rc<EngineInstance>,
        parameters: &Rc<PhysicsSystemCreateParameters>,
    ) {
        let object = instance.owner();
        match object {
            Some(object) if !Self::same_object(Some(&object), Some(owner)) => {
                PhysicsSystem::remake_bodies(&object, parameters, 0.0);
                let root = Hierarchy::require_object(Some(&owner.required_instance().root()));
                PhysicsSystem::attach(&root, &object);
                if parameters.collision_state.get() {
                    object
                        .required_collision_state_manager()
                        .enable_collisions(true, true);
                }
            }
            _ => {
                for child in instance.children() {
                    Self::remake_child(owner, &child, parameters);
                }
            }
        }
    }
    pub fn unmake_child(owner: Option<&Rc<dyn GameObject>>, instance: &Rc<EngineInstance>) {
        let object = instance.owner();
        match object {
            Some(object) if !Self::same_object(Some(&object), owner) => {
                Self::unmake_bodies(&object);
            }
            _ => {
                for child in instance.children() {
                    Self::unmake_child(owner, &child);
                }
            }
        }
    }
    pub fn unmake_bodies(object: &Rc<dyn GameObject>) {
        let physical = object.required_physical();
        *object.game_object_base().physical.borrow_mut() = None;
        object.game_object_base().system.set(SystemId::none());
        physical.dispose();

        if let Some(instance) = Self::instance_of(object) {
            for child in instance.children() {
                PhysicsSystem::unmake_child(Some(object), &child);
            }
        }
    }
    pub fn phantom_template(
        parameters: &Rc<PhysicsSystemPhantomParameters>,
    ) -> PhysicsPhantomParameters {
        PhysicsPhantomParameters {
            position: parameters.position.get(),
            orientation: Quaternion::from_matrix(parameters.orientation),
            group: parameters.collision_group.get(),
            unmovable: parameters.unmovable.get(),
            full_collision: parameters.full_collision.get(),
        }
    }
    pub fn update_joints(parent: Option<&Rc<EngineInstance>>, owner: Option<&Rc<dyn GameObject>>) {
        let Some(parent) = parent else {
            return;
        };

        let parent_transform = parent.transform();

        for child in parent.children() {
            if Self::same_object(child.owner().as_ref(), owner) {
                let mut transform = parent_transform;
                Self::apply_joint(&mut transform, &child);
                child.set_transform(transform);
                let (radius, center) = child.get_bounding_sphere(false);
                child.set_bounding_sphere(radius, center, false);
                Self::update_joints(Some(&child), owner);
            }
        }
    }
    pub fn any_active() -> bool {
        Self::with_systems(|systems| !systems.borrow().is_empty())
    }
    pub fn make_physical(
        object: Rc<dyn GameObject>,
        parameters: &Rc<PhysicsSystemCreateParameters>,
    ) {
        let instance = Self::instance_of(&object);
        if let Some(instance) = instance.as_ref() {
            instance.set_owner(Some(object.clone()));
        }
        let name = instance
            .as_ref()
            .map(|instance| instance.part_name())
            .unwrap_or_default();
        let id = name.crc;
        Self::add_part(&object, id, instance.clone());

        let part = object
            .get_archetype()
            .get_physical_part(id)
            .unwrap_or_else(PhysicsArchetype::get_default_part);
        Self::make_part_physical(&object, part, parameters);

        if Self::physical_of(&object).is_none() {
            Log::error(&format!(
                "MakePhysical: failed to create the physics object for part ({}) in file ({}).",
                name.name.as_deref().unwrap_or(""),
                object
                    .get_archetype()
                    .archetype_root_base()
                    .archetype_file
                    .borrow()
                    .get_string()
            ));
            return;
        }

        let child_parameters = PhysicsSystemCreateParameters::duplicate(parameters);
        child_parameters.unmovable.set(false);
        if parameters.anim_technique.get() == GameObjectBase::ANIM_GOLEM {
            child_parameters.mass.set(Self::golem_child_mass());
            child_parameters
                .linear_damping
                .set(Self::golem_child_linear_damping());
            child_parameters
                .angular_damping
                .set(Self::golem_child_angular_damping());
        } else if parameters.anim_technique.get() == GameObjectBase::ANIM_ATTACHED {
            child_parameters.mass.set(1.0);
            child_parameters
                .linear_damping
                .set(Self::default_linear_damping());
            child_parameters
                .angular_damping
                .set(Self::default_angular_damping());
        }

        if let Some(instance) = instance.as_ref() {
            for child in instance.children() {
                Self::make_child_physical(object.clone(), &child, &child_parameters);
            }
        }

        if parameters.collision_state.get() {
            object.enable_collisions(true);
        }
    }
    pub fn make_physical_ball(
        object: Rc<dyn GameObject>,
        radius: f32,
        parameters: &Rc<PhysicsSystemCreateParameters>,
    ) {
        let mut body = Self::body_parameters(parameters, false);
        body.unmovable = parameters.unmovable.get();

        let system =
            Self::with_systems(|systems| systems.borrow()[&parameters.system.get()].clone());
        let physical = system.create_ball(
            object.get_position(),
            object.get_orientation(),
            radius,
            body,
            Some(&object),
        );
        *object.game_object_base().physical.borrow_mut() = Some(physical);
        object.game_object_base().system.set(system.system_id);

        if parameters.collision_state.get() && Self::physical_of(&object).is_some() {
            let manager = PhysicsSystemCollisionStateManager::new(object.clone());
            *object
                .game_object_base()
                .collision_state_manager
                .borrow_mut() = Some(manager.clone());
            manager.enable_collisions(true, true);
        }

        if let Some(instance) = Self::instance_of(&object) {
            instance.set_owner(Some(object.clone()));
        }
    }
    pub fn startup(system: SystemId) {
        let existing = Self::with_systems(|systems| systems.borrow().get(&system).cloned());
        let system_physics = match existing {
            Some(system_physics) => system_physics,
            None => {
                let system_physics = StarSystemPhysics::new(system);
                Self::with_systems(|systems| {
                    systems.borrow_mut().insert(system, system_physics.clone())
                });
                system_physics
            }
        };
        system_physics
            .startup_count
            .set(system_physics.startup_count.get().wrapping_add(1));
    }
    pub fn shutdown(system: SystemId) {
        let existing = Self::with_systems(|systems| systems.borrow().get(&system).cloned());
        if let Some(system_physics) = existing {
            system_physics
                .startup_count
                .set(system_physics.startup_count.get().wrapping_sub(1));
            if system_physics.startup_count.get() == 0 {
                system_physics.world().dispose();
                Self::with_systems(|systems| systems.borrow_mut().shift_remove(&system));
            }
        }
    }
    pub fn update(system: SystemId, delta: f32) {
        if !Self::is_profiling() {
            Self::with_systems(|systems| systems.borrow()[&system].clone()).update(delta);
            return;
        }

        let started = Self::timestamp();
        Self::with_systems(|systems| systems.borrow()[&system].clone()).update(delta);
        Self::record_update_time(started);
    }
    pub fn get_collisions(system: SystemId) -> Vec<Rc<PhysicsSystemCollisionEvent>> {
        let system_physics = Self::with_systems(|systems| systems.borrow()[&system].clone());

        system_physics.collisions.borrow().clone()
    }
    pub fn clear_collisions(system: SystemId) {
        Self::with_systems(|systems| systems.borrow()[&system].clone())
            .collisions
            .borrow_mut()
            .clear();
    }
    pub fn generate_collisions(beam: &Rc<Beam>) {
        let mut direction = beam.get_position() - beam.get_last_position();
        let length = direction.magnitude();
        if length as f64 > 0.0001 {
            let system_id = beam.required_object_database().required_system().get_id();
            let system_physics = Self::with_systems(|systems| systems.borrow()[&system_id].clone());
            direction *= 1.0 / length;
            system_physics.generate_collisions(beam.clone(), direction, length);
        }
    }
    pub fn find_ray_collisions(
        system: SystemId,
        ray_start: Vector,
        ray_end: Vector,
        hits: &[Rc<PhysicsSystemRayHit>],
    ) -> i32 {
        let system_physics = Self::with_systems(|systems| systems.borrow().get(&system).cloned());
        match system_physics {
            Some(system_physics) => system_physics.find_ray_collisions(ray_start, ray_end, hits),
            None => 0,
        }
    }
    pub fn find_ray_intersect(
        object: &Rc<dyn GameObject>,
        ray_start: Vector,
        ray_end: Vector,
        hits: &[Rc<PhysicsSystemRayHit>],
    ) -> i32 {
        let max_hits = hits.len();
        let mut direction = ray_end - ray_start;
        let length = direction.magnitude();
        direction *= 1.0 / length;

        let mut ray_hits = vec![PhysicsRayHit::default(); max_hits];
        let start = ray_start;
        let ray_direction = direction;
        let count =
            object
                .required_physical()
                .ray_hits(&start, &ray_direction, length, &mut ray_hits);
        for hit_index in 0..count as usize {
            let hit_object = Self::require_game_object(ray_hits[hit_index].user.as_ref());
            *hits[hit_index].object.borrow_mut() = Some(hit_object.clone());
            hits[hit_index]
                .position
                .set(ray_start + direction * ray_hits[hit_index].distance);
            hits[hit_index]
                .normal
                .set(hit_object.get_orientation() * ray_hits[hit_index].normal_object_space);
            hits[hit_index].part.set(ray_hits[hit_index].part);
        }
        count
    }
    pub fn find_sphere_collisions(
        system: SystemId,
        center: Vector,
        radius: f32,
        objects: &mut [Option<Rc<dyn GameObject>>],
    ) -> i32 {
        Self::with_systems(|systems| systems.borrow()[&system].clone())
            .find_sphere_collisions(center, radius, objects)
    }
    pub fn detach_part(
        instance: &Rc<EngineInstance>,
        parameters: &Rc<PhysicsSystemDetachParameters>,
    ) -> Option<Rc<dyn GameObject>> {
        instance.detach();
        let object = Hierarchy::require_object(Some(instance));
        if Self::instance_of(&object).is_some_and(|own| Rc::ptr_eq(&own, instance)) {
            Self::detach(&object, parameters);
            return Some(object);
        }
        Self::make_detached_part(&object, instance, parameters)
    }
    pub fn destroy_part(instance: &Rc<EngineInstance>) {
        instance.detach();
        let object = Hierarchy::require_object(Some(instance));
        if Self::instance_of(&object).is_some_and(|own| Rc::ptr_eq(&own, instance)) {
            object.release();
            return;
        }

        object.game_object_base().parts.borrow_mut().retain(|part| {
            !Hierarchy::is_descendant(Some(instance), part.instance.borrow().as_ref())
        });
        instance.destroy();
    }
    pub fn remake_physical(
        object: &Rc<dyn GameObject>,
        parameters: &Rc<PhysicsSystemCreateParameters>,
        radius: f32,
    ) {
        Self::remake_bodies(object, parameters, radius);
        if parameters.collision_state.get() {
            object.enable_collisions(true);
        }
    }
    pub fn unmake_physical(object: &Rc<dyn GameObject>) {
        Self::unmake_bodies(object);
    }
    pub fn create_phantom(
        parameters: &Rc<PhysicsSystemPhantomParameters>,
        radius: f32,
        handle: &mut Option<Rc<PhysicsSystemPhantom>>,
    ) {
        let phantom_template = Self::phantom_template(parameters);
        let system =
            Self::with_systems(|systems| systems.borrow()[&parameters.system.get()].clone());
        *handle = Some(PhysicsSystemPhantom::new(
            &system,
            phantom_template,
            radius,
            parameters.callback.borrow().clone(),
        ));
    }
    pub fn create_phantom_part(
        parameters: &Rc<PhysicsSystemPhantomParameters>,
        part: &Rc<PhysicsArchetypePart>,
        handle: &mut Option<Rc<PhysicsSystemPhantom>>,
    ) {
        let Some(surface) = part.surface.borrow().clone() else {
            Log::warning("Failed to create Phantom surface.");
            *handle = None;
            return;
        };

        let phantom_template = Self::phantom_template(parameters);
        let system =
            Self::with_systems(|systems| systems.borrow()[&parameters.system.get()].clone());
        *handle = Some(PhysicsSystemPhantom::new_surface(
            &system,
            phantom_template,
            &surface,
            parameters.callback.borrow().clone(),
        ));
    }
    pub fn destroy_phantom(phantom: Option<&Rc<PhysicsSystemPhantom>>) {
        let Some(phantom) = phantom else {
            return;
        };

        let attached = phantom.attached.borrow().clone();
        if let Some(attached) = attached {
            let mut phantoms = attached.game_object_base().phantoms.borrow_mut();
            if let Some(index) = phantoms.iter().position(|other| Rc::ptr_eq(other, phantom)) {
                phantoms.remove(index);
            }
        }
        phantom.handle().dispose();
    }
    pub fn get_phantom_collision_state(phantom: Option<&Rc<PhysicsSystemPhantom>>) -> bool {
        if let Some(phantom) = phantom {
            return phantom.handle().collision_enabled();
        }
        false
    }
    pub fn set_phantom_collision_state(phantom: Option<&Rc<PhysicsSystemPhantom>>, enable: bool) {
        if let Some(phantom) = phantom {
            phantom.handle().set_collision_enabled(enable);
        }
    }
    pub fn attach_phantom(object: Rc<dyn GameObject>, phantom: Option<&Rc<PhysicsSystemPhantom>>) {
        let Some(phantom) = phantom else {
            return;
        };
        Self::detach_phantom(Some(phantom));

        let position = phantom.handle().position();
        let distance = (object.get_position() - position).magnitude();
        phantom
            .handle()
            .attach(&object.required_physical(), distance);
        object
            .game_object_base()
            .phantoms
            .borrow_mut()
            .push(phantom.clone());
        *phantom.attached.borrow_mut() = Some(object);
    }
    pub fn detach_phantom(phantom: Option<&Rc<PhysicsSystemPhantom>>) {
        let Some(phantom) = phantom else {
            return;
        };
        let attached = phantom.attached.borrow().clone();
        let Some(object) = attached else {
            return;
        };

        *phantom.attached.borrow_mut() = None;
        object
            .game_object_base()
            .phantoms
            .borrow_mut()
            .retain(|attached| !Rc::ptr_eq(attached, phantom));

        phantom.handle().detach(object.required_physical().group());
    }
    pub fn set_phantom_position(phantom: Option<&Rc<PhysicsSystemPhantom>>, position: Vector) {
        let Some(phantom) = phantom else {
            return;
        };

        let new_position = position;
        phantom.handle().set_position(new_position);
    }
    pub fn get_phantom_position(phantom: Option<&Rc<PhysicsSystemPhantom>>, position: &mut Vector) {
        let Some(phantom) = phantom else {
            return;
        };

        let phantom_position = phantom.handle().position();
        *position = phantom_position;
    }
    pub fn get_closest_phantom_intruder_position(
        phantom: Option<&Rc<PhysicsSystemPhantom>>,
        types: ObjectTypeSet,
        ignore: ObjectId,
        closest: &mut Option<Rc<dyn SimpleObject>>,
        position: &mut Vector,
    ) {
        let Some(phantom) = phantom else {
            return;
        };

        let mut intruders = Self::with_intruders(|cell| std::mem::take(&mut *cell.borrow_mut()));
        let mut count = phantom.handle().get_intruders(&mut intruders);
        if count as usize > intruders.len() {
            intruders = vec![PhysicsIntruder::default(); count as usize];
            count = phantom.handle().get_intruders(&mut intruders);
        }

        let mut best = f32::MAX;
        for intruder in &intruders[..count.max(0) as usize] {
            let root = Hierarchy::get_root(&Self::require_game_object(intruder.user.as_ref()));
            let simple = root.as_ref().and_then(|root| root.as_simple_object());
            let Some(simple) = simple else {
                continue;
            };
            if !types.contains(simple.simple_object_base().r#type.get())
                || simple.simple_object_base().id.get() == ignore
            {
                continue;
            }
            if intruder.squared_distance < best {
                best = intruder.squared_distance;
                *position = intruder.closest_point;
                *closest = Some(simple);
            }
        }
        let cleared = (count.max(0) as usize).min(intruders.len());
        for intruder in intruders[..cleared].iter_mut() {
            *intruder = PhysicsIntruder::default();
        }
        Self::with_intruders(|cell| *cell.borrow_mut() = intruders);
    }
}

pub trait PhysicsSystemIPhantomCallback: Any {
    fn enter(&self, object: &Rc<dyn GameObject>);
    fn leave(&self, object: &Rc<dyn GameObject>);
}

#[derive(Default)]
pub struct PhysicsSystemPhantomParameters {
    pub this: Weak<Self>,
    pub system: Cell<SystemId>,
    pub unmovable: Cell<bool>,
    pub full_collision: Cell<bool>,
    pub collision_group: Cell<CollisionGroup>,
    pub position: Cell<Vector>,
    pub orientation: Matrix3,
    pub callback: RefCell<Option<Rc<dyn PhysicsSystemIPhantomCallback>>>,
}

impl PhysicsSystemPhantomParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            orientation: Matrix3::identity(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct PhysicsSystemDetachParameters {
    pub this: Weak<Self>,
    pub linear_damping: Cell<f32>,
    pub angular_damping: Cell<Vector>,
    pub collision_group: Cell<CollisionGroup>,
    pub mass: Cell<f32>,
    pub has_inertia: Cell<bool>,
    pub inertia: Cell<Vector>,
}

impl PhysicsSystemDetachParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            linear_damping: Cell::new(PhysicsSystem::default_linear_damping()),
            angular_damping: Cell::new(PhysicsSystem::default_angular_damping()),
            mass: Cell::new(1.0),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct PhysicsSystemRayHit {
    pub this: Weak<Self>,
    pub object: RefCell<Option<Rc<dyn GameObject>>>,
    pub position: Cell<Vector>,
    pub normal: Cell<Vector>,
    pub part: Cell<u32>,
}

impl PhysicsSystemRayHit {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: RefCell::new(Default::default()),
            position: Cell::new(Default::default()),
            normal: Cell::new(Default::default()),
            part: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_object(&self) -> Rc<dyn GameObject> {
        self.object
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The ray hit has no object."))
    }
}

#[derive(Default)]
pub struct PhysicsSystemCollisionEvent {
    pub this: Weak<Self>,
    pub object_a: RefCell<Option<Rc<dyn GameObject>>>,
    pub object_b: RefCell<Option<Rc<dyn GameObject>>>,
    pub part_a: Cell<u32>,
    pub part_b: Cell<u32>,
    pub position: Cell<Vector>,
    pub normal: Cell<Vector>,
    pub impulse: Cell<Vector>,
}

impl PhysicsSystemCollisionEvent {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object_a: RefCell::new(Default::default()),
            object_b: RefCell::new(Default::default()),
            part_a: Cell::new(Default::default()),
            part_b: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            normal: Cell::new(Default::default()),
            impulse: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait PhysicsSystemIController: IPhysicsControllerUser + Any {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState>;
    fn handle(&self) -> Option<Rc<PhysicsController>> {
        self.controller_state().handle.borrow().clone()
    }
    fn required_handle(&self) -> Rc<PhysicsController> {
        self.handle()
            .unwrap_or_else(|| panic!("The controller has no object."))
    }
    fn wakeup(&self) {
        if let Some(handle) = self.handle() {
            handle.wakeup();
        }
    }
    fn push(&self, force: Vector, time: f32) {
        self.required_handle().push(&force, time);
    }
    fn rotate(&self, torque: Vector, time: f32) {
        self.required_handle().rotate(&torque, time);
    }
}

impl dyn PhysicsSystemIController {
    pub fn register(controller: &Rc<dyn PhysicsSystemIController>, object: &Rc<dyn GameObject>) {
        if controller.handle().is_none() {
            let user: Rc<dyn IPhysicsControllerUser> = controller.clone();
            *controller.controller_state().handle.borrow_mut() =
                Some(PhysicsController::new(&user));
        }
        controller
            .required_handle()
            .register(&object.required_physical());
    }
    pub fn un_register(controller: &Rc<dyn PhysicsSystemIController>) {
        if let Some(handle) = controller.handle() {
            handle.unregister();
        }
    }
}

#[derive(Default)]
pub struct PhysicsSystemControllerState {
    pub this: Weak<Self>,
    pub handle: RefCell<Option<Rc<PhysicsController>>>,
}

impl PhysicsSystemControllerState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            handle: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let handle = self.handle.borrow().clone();
        if let Some(handle) = handle {
            handle.dispose();
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
}

pub struct PhysicsSystemObjectControllerBase {
    pub this: Weak<Self>,
    pub golem: OnceCell<Rc<PhysicsGolem>>,
}

impl PhysicsSystemObjectControllerBase {
    pub fn new(body: &Rc<PhysicsBody>, parameters: PhysicsGolemParameters) -> Self {
        let value = Self::new_deferred();
        value.create_golem(body, parameters, None);
        value
    }
    pub fn new_deferred() -> Self {
        Self {
            this: Weak::new(),
            golem: OnceCell::new(),
        }
    }
    pub fn create_golem(
        &self,
        body: &Rc<PhysicsBody>,
        parameters: PhysicsGolemParameters,
        user: Option<&Rc<dyn IPhysicsGolemUser>>,
    ) {
        if self.golem.set(body.add_golem(&parameters, user)).is_err() {
            panic!("The controller already has a golem.");
        }
    }
    pub fn golem(&self) -> Rc<PhysicsGolem> {
        self.golem
            .get()
            .expect("The controller has no golem.")
            .clone()
    }
    pub fn new_rc(body: &Rc<PhysicsBody>, parameters: PhysicsGolemParameters) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(body, parameters);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait PhysicsSystemObjectController: Any {
    fn physics_system_object_controller_base(&self) -> &PhysicsSystemObjectControllerBase;
    fn physics_system_object_controller_rc(&self) -> Rc<dyn PhysicsSystemObjectController>;
    fn destruct(&self) {
        physics_system_object_controller_destruct(self)
    }
    fn delete(&self) {
        self.destruct();
    }
}

pub fn physics_system_object_controller_destruct<This: PhysicsSystemObjectController + ?Sized>(
    this: &This,
) {
    this.physics_system_object_controller_base()
        .golem()
        .dispose();
}

impl PhysicsSystemObjectController for PhysicsSystemObjectControllerBase {
    fn physics_system_object_controller_base(&self) -> &PhysicsSystemObjectControllerBase {
        self
    }
    fn physics_system_object_controller_rc(&self) -> Rc<dyn PhysicsSystemObjectController> {
        self.rc()
    }
}

pub struct PhysicsSystemCollisionStateManager {
    pub this: Weak<Self>,
    pub game_object: Rc<dyn GameObject>,
    pub state: Rc<PhysicsCollisionState>,
}

impl PhysicsSystemCollisionStateManager {
    pub fn new(object: Rc<dyn GameObject>) -> Rc<Self> {
        let mut phantom_physics = false;
        let archetype = object.game_object_base().archetype.borrow().clone();
        if let Some(root_archetype) = archetype {
            phantom_physics = root_archetype.archetype_root_base().phantom_physics.get();
        }
        let state = PhysicsCollisionState::new(phantom_physics);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            game_object: object,
            state,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn physical(&self) -> Option<Rc<PhysicsBody>> {
        self.game_object
            .game_object_base()
            .physical
            .borrow()
            .clone()
    }
    pub fn destruct(&self) {
        self.state.destroy(self.physical().as_deref());
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn enable_collisions(&self, enable: bool, force: bool) {
        if let Some(physical) = self.physical() {
            self.state.enable(&physical, enable, force);
        }
    }
    pub fn get_desired_collision_state(&self) -> bool {
        match self.physical() {
            Some(physical) => self.state.is_desired(&physical),
            None => false,
        }
    }
    pub fn update(&self) {
        if let Some(physical) = self.physical() {
            self.state.update(&physical);
        }
    }
}

#[derive(Default)]
pub struct PhysicsSystemCreateParameters {
    pub this: Weak<Self>,
    pub mass: Cell<f32>,
    pub linear_damping: Cell<f32>,
    pub angular_damping: Cell<Vector>,
    pub system: Cell<SystemId>,
    pub anim_technique: Cell<i32>,
    pub unmovable: Cell<bool>,
    pub collision_state: Cell<bool>,
    pub collision_group: Cell<CollisionGroup>,
    pub has_inertia: Cell<bool>,
    pub moment_of_inertia: Cell<Vector>,
}

impl PhysicsSystemCreateParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            mass: Cell::new(1.0),
            linear_damping: Cell::new(PhysicsSystem::default_linear_damping()),
            angular_damping: Cell::new(PhysicsSystem::default_angular_damping()),
            anim_technique: Cell::new(GameObjectBase::ANIM_ATTACHED),
            collision_state: Cell::new(true),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<PhysicsSystemCreateParameters> {
        let copy = PhysicsSystemCreateParameters::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<PhysicsSystemCreateParameters>) {
        self.mass.set(other.mass.get());
        self.linear_damping.set(other.linear_damping.get());
        self.angular_damping.set(other.angular_damping.get());
        self.system.set(other.system.get());
        self.anim_technique.set(other.anim_technique.get());
        self.unmovable.set(other.unmovable.get());
        self.collision_state.set(other.collision_state.get());
        self.collision_group.set(other.collision_group.get());
        self.has_inertia.set(other.has_inertia.get());
        self.moment_of_inertia.set(other.moment_of_inertia.get());
    }
}

pub struct PhysicsSystemSavedCollisionState {
    pub this: Weak<Self>,
    pub object: Rc<dyn GameObject>,
    pub enabled: bool,
}

impl PhysicsSystemSavedCollisionState {
    pub fn new(object: Rc<dyn GameObject>, enabled: bool) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object,
            enabled,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct PhysicsSystemPhantom {
    pub this: Weak<Self>,
    pub handle: OnceCell<Rc<PhysicsPhantom>>,
    pub callback: Option<Rc<dyn PhysicsSystemIPhantomCallback>>,
    pub attached: RefCell<Option<Rc<dyn GameObject>>>,
}

impl PhysicsSystemPhantom {
    fn new_empty(callback: Option<Rc<dyn PhysicsSystemIPhantomCallback>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            handle: OnceCell::new(),
            callback,
            attached: RefCell::new(None),
        })
    }
    fn user(phantom: &Rc<Self>) -> Option<Rc<dyn IPhysicsPhantomUser>> {
        if phantom.callback.is_some() {
            let user: Rc<dyn IPhysicsPhantomUser> = phantom.clone();
            Some(user)
        } else {
            None
        }
    }
    pub fn new(
        system: &Rc<StarSystemPhysics>,
        template: PhysicsPhantomParameters,
        radius: f32,
        callback: Option<Rc<dyn PhysicsSystemIPhantomCallback>>,
    ) -> Rc<Self> {
        let phantom = Self::new_empty(callback);
        let user = Self::user(&phantom);
        let handle = PhysicsPhantom::create_ball(&system.world(), &template, radius, user.as_ref());
        let _ = phantom.handle.set(handle);
        phantom
    }
    pub fn new_surface(
        system: &Rc<StarSystemPhysics>,
        template: PhysicsPhantomParameters,
        surface: &Rc<PhysicsSurface>,
        callback: Option<Rc<dyn PhysicsSystemIPhantomCallback>>,
    ) -> Rc<Self> {
        let phantom = Self::new_empty(callback);
        let user = Self::user(&phantom);
        let handle =
            PhysicsPhantom::create_shape(&system.world(), &template, surface, user.as_ref());
        let _ = phantom.handle.set(handle);
        phantom
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn handle(&self) -> Rc<PhysicsPhantom> {
        self.handle
            .get()
            .expect("The phantom has no physics handle.")
            .clone()
    }
}

impl IPhysicsPhantomUser for PhysicsSystemPhantom {
    fn object_entered(&self, user: &Rc<dyn IPhysicsObjectUser>) {
        if let Some(callback) = self.callback.as_ref() {
            callback.enter(&PhysicsSystem::require_game_object(Some(user)));
        }
    }
    fn object_left(&self, user: &Rc<dyn IPhysicsObjectUser>) {
        if let Some(callback) = self.callback.as_ref() {
            callback.leave(&PhysicsSystem::require_game_object(Some(user)));
        }
    }
}

#[derive(Default)]
pub struct PhysicsSystemUpdateProfile {
    pub this: Weak<Self>,
    pub updates_per_report: Cell<i32>,
    pub updates: Cell<i64>,
    pub total_ticks: Cell<i64>,
    pub window_ticks: Cell<i64>,
    pub longest_ticks: Cell<i64>,
    pub ticks_per_second: Cell<i64>,
}

impl PhysicsSystemUpdateProfile {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            updates_per_report: Cell::new(-1),
            updates: Cell::new(0),
            total_ticks: Cell::new(Default::default()),
            window_ticks: Cell::new(Default::default()),
            longest_ticks: Cell::new(Default::default()),
            ticks_per_second: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
