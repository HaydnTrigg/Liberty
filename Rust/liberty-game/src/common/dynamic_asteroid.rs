use crate::common::EngineObject;
use crate::common::EngineObjectBase;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::ICommonObjectLink;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::SystemId;
use crate::common::UpdateLevel;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::BoundingSphere;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_physics::world::IPhysicsObjectUser;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DynamicAsteroid {
    pub this: Weak<Self>,
    pub base: GameObjectBase,
}

impl DynamicAsteroid {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameObjectBase::new(GameObjectClass::DynamicAsteroid),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn cast(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<DynamicAsteroid>> {
        object.and_then(|object| object.downcast::<DynamicAsteroid>())
    }
    pub fn cast_base(base: Option<&Rc<dyn ICommonObjectLink>>) -> Option<Rc<DynamicAsteroid>> {
        match base {
            Some(base) => Self::cast(base.common_object().as_ref()),
            None => None,
        }
    }
    pub fn initialize(&self, parameters: &Rc<DynamicAsteroidCreateParameters>) {
        self.initialize_physics(parameters.system);
    }
    pub fn initialize_physics(&self, system: SystemId) {
        let parameters = PhysicsSystemCreateParameters::new();
        parameters
            .collision_group
            .set(PhysicsSystem::dynamic_asteroid_group());
        parameters.unmovable.set(false);
        parameters.mass.set(1.0);
        parameters.linear_damping.set(0.00001);
        parameters.angular_damping.set(Vector::default());
        parameters.system.set(system);
        PhysicsSystem::make_physical(self.rc(), &parameters);
    }
}

impl EngineObject for DynamicAsteroid {
    fn engine_object_base(&self) -> &EngineObjectBase {
        &self.base.base
    }
    fn engine_object_rc(&self) -> Rc<dyn EngineObject> {
        self.rc()
    }
    fn destruct(&self) {
        let object: Rc<dyn GameObject> = self.rc();
        PhysicsSystem::set_collision_state(&object, false);
        crate::common::game_object_destruct(self);
    }
}

impl GameObject for DynamicAsteroid {
    fn game_object_base(&self) -> &GameObjectBase {
        &self.base
    }
    fn game_object_rc(&self) -> Rc<dyn GameObject> {
        self.rc()
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> i32 {
        crate::common::game_object_update(self, delta, level)
    }
}

impl IInstanceHandler for DynamicAsteroid {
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

impl IPhysicsObjectUser for DynamicAsteroid {
    fn has_part(&self, part: u32) -> bool {
        crate::common::game_object_has_part(self, part)
    }
}

#[derive(Default)]
pub struct DynamicAsteroidCreateParameters {
    pub this: Weak<Self>,
    pub system: SystemId,
}

impl DynamicAsteroidCreateParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
