use crate::common::ArchetypeRoot;
use crate::common::EngineObject;
use crate::common::EngineObjectBase;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::IWatchable;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::SimpleObject;
use crate::common::SimpleObjectBase;
use crate::common::SimpleObjectCreateParameters;
use crate::common::SimpleObjectCreateParametersBase;
use crate::common::SystemId;
use crate::common::UpdateLevel;
use crate::common::WatchableState;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::BoundingSphere;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_physics::world::IPhysicsObjectUser;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Asteroid {
    pub this: Weak<Self>,
    pub base: SimpleObjectBase,
    pub asteroid_id: Cell<u32>,
    pub mine: Cell<bool>,
    pub instant_kill: Cell<bool>,
    pub asteroid_system: Cell<SystemId>,
}

impl Asteroid {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SimpleObjectBase::new(GameObjectClass::Asteroid),
            asteroid_id: Cell::new(0),
            mine: Cell::new(false),
            instant_kill: Cell::new(false),
            asteroid_system: Cell::new(SystemId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_asteroid_id(&self) -> u32 {
        self.asteroid_id.get()
    }
    pub fn is_mine(&self) -> bool {
        self.mine.get()
    }
    pub fn is_instant_kill(&self) -> bool {
        self.instant_kill.get()
    }
    pub fn set_system(&self, system: SystemId) {
        self.asteroid_system.set(system);
    }
    pub fn initialize_create_parameters(&self, parameters: &Rc<AsteroidCreateParameters>) {
        let simple: Rc<dyn SimpleObjectCreateParameters> = parameters.clone();
        crate::common::simple_object_initialize(self, &simple);
        self.asteroid_id.set(parameters.asteroid_id.get());
        self.mine.set(parameters.mine.get());
        self.instant_kill.set(parameters.instant_kill.get());
    }
}

impl EngineObject for Asteroid {
    fn engine_object_base(&self) -> &EngineObjectBase {
        &self.base.base.base
    }
    fn engine_object_rc(&self) -> Rc<dyn EngineObject> {
        self.rc()
    }
    fn destruct(&self) {
        let object: Rc<dyn GameObject> = self.rc();
        PhysicsSystem::set_collision_state(&object, false);
        crate::common::simple_object_destruct(self);
    }
}

impl GameObject for Asteroid {
    fn game_object_base(&self) -> &GameObjectBase {
        &self.base.base
    }
    fn game_object_rc(&self) -> Rc<dyn GameObject> {
        self.rc()
    }
    fn get_velocity(&self) -> Vector {
        Vector::new(0.0, 0.0, 0.0)
    }
    fn open(&self, root: Rc<dyn ArchetypeRoot>) {
        crate::common::simple_object_open(self, root)
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> i32 {
        crate::common::game_object_update(self, delta, level)
    }
    fn unmake_physical(&self) {
        crate::common::simple_object_unmake_physical(self)
    }
    fn get_physical_radius(&self, center: &mut Vector) -> f32 {
        crate::common::simple_object_get_physical_radius(self, center)
    }
    fn beam_object(&self, position: Vector, orientation: Matrix3, wake: bool) {
        crate::common::simple_object_beam_object(self, position, orientation, wake)
    }
}

impl SimpleObject for Asteroid {
    fn simple_object_base(&self) -> &SimpleObjectBase {
        &self.base
    }
    fn simple_object_rc(&self) -> Rc<dyn SimpleObject> {
        self.rc()
    }
    fn initialize_physics(&self, _velocity: Vector, _angular_velocity: Vector) {
        let parameters = PhysicsSystemCreateParameters::new();
        parameters
            .collision_group
            .set(PhysicsSystem::asteroid_group());
        parameters.unmovable.set(true);
        parameters.mass.set(1000.0);
        parameters.linear_damping.set(1000000.0);
        parameters
            .angular_damping
            .set(Vector::new(1000000.0, 1000000.0, 1000000.0));
        parameters.system.set(self.asteroid_system.get());
        PhysicsSystem::make_physical(self.rc(), &parameters);
    }
}

impl IInstanceHandler for Asteroid {
    fn bounds(&self) -> BoundingSphere {
        crate::common::engine_object_bounds(self)
    }
    fn set_bounds(&self, bounds: BoundingSphere) {
        crate::common::engine_object_set_bounds(self, bounds)
    }
    fn initialize_instance(&self, instance: &Rc<EngineInstance>) {
        crate::common::engine_object_initialize_instance(self, instance)
    }
    fn create_instance(&self) {
        crate::common::engine_object_create_instance(self)
    }
    fn destroy_instance(&self) {
        crate::common::game_object_destroy_instance(self)
    }
    fn set_position(&self, position: Vector) {
        crate::common::engine_object_set_position(self, position)
    }
    fn get_position(&self) -> Vector {
        crate::common::engine_object_get_position(self)
    }
    fn set_orientation(&self, orientation: Matrix3) {
        crate::common::engine_object_set_orientation(self, orientation)
    }
    fn get_orientation(&self) -> Matrix3 {
        crate::common::engine_object_get_orientation(self)
    }
    fn set_transform(&self, transform: Transform) {
        crate::common::engine_object_set_transform(self, transform)
    }
    fn get_transform(&self) -> Transform {
        crate::common::engine_object_get_transform(self)
    }
    fn joint_changed(&self) -> bool {
        crate::common::engine_object_joint_changed(self)
    }
}

impl IPhysicsObjectUser for Asteroid {
    fn has_part(&self, part: u32) -> bool {
        crate::common::game_object_has_part(self, part)
    }
}

impl IWatchable for Asteroid {
    fn watchable_state(&self) -> Rc<WatchableState> {
        crate::common::simple_object_watchable_state(self)
    }
}

#[derive(Default)]
pub struct AsteroidCreateParameters {
    pub this: Weak<Self>,
    pub base: SimpleObjectCreateParametersBase,
    pub asteroid_id: Cell<u32>,
    pub cube_id: Cell<u32>,
    pub mine: Cell<bool>,
    pub instant_kill: Cell<bool>,
}

impl AsteroidCreateParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SimpleObjectCreateParametersBase::new(),
            asteroid_id: Cell::new(0),
            cube_id: Cell::new(0),
            mine: Cell::new(false),
            instant_kill: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl SimpleObjectCreateParameters for AsteroidCreateParameters {
    fn simple_object_create_parameters_base(&self) -> &SimpleObjectCreateParametersBase {
        &self.base
    }
    fn simple_object_create_parameters_rc(&self) -> Rc<dyn SimpleObjectCreateParameters> {
        self.rc()
    }
}
