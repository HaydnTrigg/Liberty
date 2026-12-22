use crate::common::Archetype;
use crate::common::ArchetypeId;
use crate::common::ArchetypeMotorData;
use crate::common::ArchetypeMunition;
use crate::common::ArchetypeRoot;
use crate::common::BaseWatcher;
use crate::common::EngineObject;
use crate::common::EngineObjectBase;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::ICommonObjectLink;
use crate::common::IWatchable;
use crate::common::Munition;
use crate::common::MunitionBase;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::Projectile;
use crate::common::ProjectileBase;
use crate::common::ProjectileCreateParameters;
use crate::common::ProjectileCreateParametersBase;
use crate::common::SimpleObject;
use crate::common::SimpleObjectBase;
use crate::common::SimpleObjectCreateParameters;
use crate::common::SimpleObjectCreateParametersBase;
use crate::common::SpaceObject;
use crate::common::SubObjectIds;
use crate::common::UpdateLevel;
use crate::common::WatchableState;
use crate::common::Watcher;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::BoundingSphere;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_physics::world::CollisionGroup;
use liberty_physics::world::IPhysicsObjectUser;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Guided {
    pub this: Weak<Self>,
    pub base: MunitionBase,
    pub target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub sub_target: Cell<u16>,
    pub motor: RefCell<Option<Rc<ArchetypeMotorData>>>,
    pub age: Cell<f32>,
}

impl Guided {
    pub fn new(object_class: GameObjectClass) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MunitionBase::new(object_class),
            target: Watcher::new(None),
            sub_target: Cell::new(SubObjectIds::NONE),
            motor: RefCell::new(None),
            age: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn cast_game_object_3(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<Guided>> {
        object.and_then(|object| object.downcast::<Guided>())
    }
    pub fn cast_i_common_object_link_3(
        base: Option<&Rc<dyn ICommonObjectLink>>,
    ) -> Option<Rc<Guided>> {
        match base {
            Some(base) => Self::cast_game_object_3(base.common_object().as_ref()),
            None => None,
        }
    }
    pub fn get_motor(&self) -> Option<Rc<ArchetypeMotorData>> {
        self.motor.borrow().clone()
    }
    pub fn get_target(&self) -> Option<Rc<dyn SpaceObject>> {
        self.target.get()
    }
    pub fn set_sub_target(&self, id: u16) {
        if self.munition_archetype().is_guided() {
            self.sub_target.set(id);
        }
    }
    pub fn set_target(&self, object: Option<&Rc<dyn SpaceObject>>) {
        if self.munition_archetype().is_guided() {
            self.target.copy_from(object);
        }
    }
    pub fn initialize_create_parameters_2(&self, parameters: &Rc<GuidedCreateParameters>) {
        let projectile: Rc<dyn ProjectileCreateParameters> = parameters.clone();
        crate::common::projectile_initialize_create_parameters(self, &projectile);
        let target = parameters.target.borrow().clone();
        self.target.copy_from(target.as_ref());
        self.sub_target.set(parameters.sub_target.get());
        self.age.set(0.0);
        let motor_id = self.munition_archetype().motor_id.get();
        *self.motor.borrow_mut() = if !motor_id.is_empty() {
            Archetype::get_motor(ArchetypeId::new(motor_id.get_id()))
        } else {
            None
        };
    }
    pub fn seeker_can_see_vector_vector_vector_munition(
        seeker_position: Vector,
        target_position: Vector,
        heading: Vector,
        munition: &Rc<ArchetypeMunition>,
    ) -> bool {
        let mut direction = target_position - seeker_position;
        if Vector::dot(direction, direction)
            < munition.seeker_range.get() * munition.seeker_range.get()
        {
            direction.normalize();
            return Vector::dot(direction, heading) >= munition.seeker_fov_cosine.get();
        }
        false
    }
    pub fn seeker_can_see(&self, position: Vector) -> bool {
        Self::seeker_can_see_vector_vector_vector_munition(
            self.get_position(),
            position,
            -self.get_orientation().get_k(),
            &self.munition_archetype(),
        )
    }
}

impl EngineObject for Guided {
    fn engine_object_base(&self) -> &EngineObjectBase {
        &self.base.base.base.base.base
    }
    fn engine_object_rc(&self) -> Rc<dyn EngineObject> {
        self.rc()
    }
    fn destruct(&self) {
        BaseWatcher::delete(&*self.target);
        crate::common::simple_object_destruct(self);
    }
}

impl GameObject for Guided {
    fn game_object_base(&self) -> &GameObjectBase {
        &self.base.base.base.base
    }
    fn game_object_rc(&self) -> Rc<dyn GameObject> {
        self.rc()
    }
    fn open(&self, root: Rc<dyn ArchetypeRoot>) {
        crate::common::simple_object_open(self, root)
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> i32 {
        self.age.set(self.age.get() + delta);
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

impl SimpleObject for Guided {
    fn simple_object_base(&self) -> &SimpleObjectBase {
        &self.base.base.base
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
            .set(self.get_archetype().archetype_root_base().mass.get());
        parameters.linear_damping.set(0.0);
        parameters.angular_damping.set(Vector::default());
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

impl Projectile for Guided {
    fn projectile_base(&self) -> &ProjectileBase {
        &self.base.base
    }
    fn projectile_rc(&self) -> Rc<dyn Projectile> {
        self.rc()
    }
    fn expire_safe_time(&self) {
        let object: Rc<dyn GameObject> = self.rc();
        PhysicsSystem::set_collision_group(&object, CollisionGroup::NONE);
    }
}

impl Munition for Guided {
    fn munition_base(&self) -> &MunitionBase {
        &self.base
    }
    fn munition_rc(&self) -> Rc<dyn Munition> {
        self.rc()
    }
}

impl IInstanceHandler for Guided {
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

impl IPhysicsObjectUser for Guided {
    fn has_part(&self, part: u32) -> bool {
        crate::common::game_object_has_part(self, part)
    }
}

impl IWatchable for Guided {
    fn watchable_state(&self) -> Rc<WatchableState> {
        crate::common::simple_object_watchable_state(self)
    }
}

#[derive(Default)]
pub struct GuidedCreateParameters {
    pub this: Weak<Self>,
    pub base: ProjectileCreateParametersBase,
    pub target: RefCell<Option<Rc<dyn SpaceObject>>>,
    pub sub_target: Cell<u16>,
}

impl GuidedCreateParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ProjectileCreateParametersBase::new(),
            target: RefCell::new(None),
            sub_target: Cell::new(SubObjectIds::NONE),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl SimpleObjectCreateParameters for GuidedCreateParameters {
    fn simple_object_create_parameters_base(&self) -> &SimpleObjectCreateParametersBase {
        &self.base.base
    }
    fn simple_object_create_parameters_rc(&self) -> Rc<dyn SimpleObjectCreateParameters> {
        self.rc()
    }
}

impl ProjectileCreateParameters for GuidedCreateParameters {
    fn projectile_create_parameters_base(&self) -> &ProjectileCreateParametersBase {
        &self.base
    }
    fn projectile_create_parameters_rc(&self) -> Rc<dyn ProjectileCreateParameters> {
        self.rc()
    }
}
