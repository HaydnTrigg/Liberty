use crate::common::ArchetypeCounterMeasure;
use crate::common::ArchetypeRoot;
use crate::common::EngineObject;
use crate::common::EngineObjectBase;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::ICommonObjectLink;
use crate::common::IWatchable;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::Projectile;
use crate::common::ProjectileBase;
use crate::common::SimpleObject;
use crate::common::SimpleObjectBase;
use crate::common::UpdateLevel;
use crate::common::WatchableState;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::BoundingSphere;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_physics::world::CollisionGroup;
use liberty_physics::world::IPhysicsObjectUser;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

pub struct CounterMeasure {
    pub this: Weak<Self>,
    pub base: ProjectileBase,
}

impl CounterMeasure {
    pub fn new(object_class: GameObjectClass) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ProjectileBase::new(object_class),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn cast_game_object_2(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<CounterMeasure>> {
        object.and_then(|object| object.downcast::<CounterMeasure>())
    }
    pub fn cast_i_common_object_link_2(
        base: Option<&Rc<dyn ICommonObjectLink>>,
    ) -> Option<Rc<CounterMeasure>> {
        match base {
            Some(base) => Self::cast_game_object_2(base.common_object().as_ref()),
            None => None,
        }
    }
    pub fn countermeasure_archetype(&self) -> Rc<ArchetypeCounterMeasure> {
        let any: Rc<dyn Any> = self.get_archetype();
        any.downcast::<ArchetypeCounterMeasure>()
            .expect("The archetype has another type.")
    }
}

impl EngineObject for CounterMeasure {
    fn engine_object_base(&self) -> &EngineObjectBase {
        &self.base.base.base.base
    }
    fn engine_object_rc(&self) -> Rc<dyn EngineObject> {
        self.rc()
    }
    fn destruct(&self) {
        crate::common::simple_object_destruct(self)
    }
}

impl GameObject for CounterMeasure {
    fn game_object_base(&self) -> &GameObjectBase {
        &self.base.base.base
    }
    fn game_object_rc(&self) -> Rc<dyn GameObject> {
        self.rc()
    }
    fn open(&self, root: Rc<dyn ArchetypeRoot>) {
        crate::common::simple_object_open(self, root)
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> i32 {
        crate::common::projectile_update(self, delta, level)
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

impl SimpleObject for CounterMeasure {
    fn simple_object_base(&self) -> &SimpleObjectBase {
        &self.base.base
    }
    fn simple_object_rc(&self) -> Rc<dyn SimpleObject> {
        self.rc()
    }
    fn initialize_physics(&self, velocity: Vector, angular_velocity: Vector) {
        let parameters = PhysicsSystemCreateParameters::new();
        parameters
            .collision_group
            .set(PhysicsSystem::collision_group_of(
                self.projectile_base().owner.get(),
            ));
        parameters.unmovable.set(false);
        parameters
            .mass
            .set(self.countermeasure_archetype().base.base.base.mass.get());
        parameters.linear_damping.set(
            self.countermeasure_archetype().linear_drag.get()
                / self.countermeasure_archetype().base.base.base.mass.get(),
        );
        parameters
            .system
            .set(self.required_object_database().required_system().get_id());
        let object: Rc<dyn GameObject> = self.rc();
        PhysicsSystem::make_physical(object.clone(), &parameters);
        PhysicsSystem::add_to_velocity(&object, velocity);
        PhysicsSystem::add_to_local_angular_velocity(
            &object,
            self.get_orientation().transpose() * angular_velocity,
        );
    }
}

impl Projectile for CounterMeasure {
    fn projectile_base(&self) -> &ProjectileBase {
        &self.base
    }
    fn projectile_rc(&self) -> Rc<dyn Projectile> {
        self.rc()
    }
    fn expire_safe_time(&self) {
        let object: Rc<dyn GameObject> = self.rc();
        PhysicsSystem::set_collision_group(&object, CollisionGroup::NONE);
    }
}

impl IInstanceHandler for CounterMeasure {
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

impl IPhysicsObjectUser for CounterMeasure {
    fn has_part(&self, part: u32) -> bool {
        crate::common::game_object_has_part(self, part)
    }
}

impl IWatchable for CounterMeasure {
    fn watchable_state(&self) -> Rc<WatchableState> {
        crate::common::simple_object_watchable_state(self)
    }
}
