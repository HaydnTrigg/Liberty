use crate::common::ArchetypeRoot;
use crate::common::EngineObject;
use crate::common::EngineObjectBase;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::GameObjectSlotTrait;
use crate::common::ICommonObjectLink;
use crate::common::IWatchable;
use crate::common::Munition;
use crate::common::MunitionBase;
use crate::common::PhysicsSystem;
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
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Beam {
    pub this: Weak<Self>,
    pub base: MunitionBase,
    pub collision_group: Cell<CollisionGroup>,
    pub velocity: Cell<Vector>,
    pub last_position: Cell<Vector>,
    pub moved: Cell<bool>,
}

impl Beam {
    pub fn new(object_class: GameObjectClass) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MunitionBase::new(object_class),
            collision_group: Cell::new(CollisionGroup::default()),
            velocity: Cell::new(Vector::default()),
            last_position: Cell::new(Vector::default()),
            moved: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn cast_game_object_3(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<Beam>> {
        object.and_then(|object| object.downcast::<Beam>())
    }
    pub fn cast_i_common_object_link_3(
        base: Option<&Rc<dyn ICommonObjectLink>>,
    ) -> Option<Rc<Beam>> {
        match base {
            Some(base) => Self::cast_game_object_3(base.common_object().as_ref()),
            None => None,
        }
    }
    pub fn get_last_position(&self) -> Vector {
        if self.moved.get() {
            return self.last_position.get();
        }
        self.get_position()
    }
    pub fn set_velocity(&self, velocity: Vector) {
        self.velocity.set(velocity);
    }
    pub fn r#move(&self, delta: f32) {
        if self.is_alive() {
            if !self.moved.get() {
                self.moved.set(true);
            }
            self.last_position.set(self.get_position());
            let base = self.engine_object_base();
            let mut transform = base.transform.get();
            transform.translation += self.velocity.get() * delta;
            base.transform.set(transform);
        }
    }
}

impl EngineObject for Beam {
    fn engine_object_base(&self) -> &EngineObjectBase {
        &self.base.base.base.base.base
    }
    fn engine_object_rc(&self) -> Rc<dyn EngineObject> {
        self.rc()
    }
    fn destruct(&self) {
        crate::common::simple_object_destruct(self)
    }
}

impl GameObject for Beam {
    fn game_object_base(&self) -> &GameObjectBase {
        &self.base.base.base.base
    }
    fn game_object_rc(&self) -> Rc<dyn GameObject> {
        self.rc()
    }
    fn get_velocity(&self) -> Vector {
        self.velocity.get()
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
    fn get_mass(&self) -> f32 {
        0.0
    }
    fn beam_object(&self, position: Vector, orientation: Matrix3, wake: bool) {
        crate::common::simple_object_beam_object(self, position, orientation, wake)
    }
}

impl SimpleObject for Beam {
    fn simple_object_base(&self) -> &SimpleObjectBase {
        &self.base.base.base
    }
    fn simple_object_rc(&self) -> Rc<dyn SimpleObject> {
        self.rc()
    }
    fn initialize_physics(&self, velocity: Vector, _angular_velocity: Vector) {
        let instance = self.engine_object_base().instance.borrow().clone();
        if let Some(instance) = instance {
            instance.set_owner(Some(self.rc()));
        }
        self.collision_group.set(PhysicsSystem::collision_group_of(
            self.projectile_base().owner.get(),
        ));
        self.velocity.set(velocity);
    }
}

impl Projectile for Beam {
    fn projectile_base(&self) -> &ProjectileBase {
        &self.base.base
    }
    fn projectile_rc(&self) -> Rc<dyn Projectile> {
        self.rc()
    }
    fn expire_safe_time(&self) {
        self.collision_group.set(CollisionGroup::NONE);
    }
}

impl Munition for Beam {
    fn munition_base(&self) -> &MunitionBase {
        &self.base
    }
    fn munition_rc(&self) -> Rc<dyn Munition> {
        self.rc()
    }
}

impl IInstanceHandler for Beam {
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

impl IPhysicsObjectUser for Beam {
    fn has_part(&self, part: u32) -> bool {
        crate::common::game_object_has_part(self, part)
    }
}

impl IWatchable for Beam {
    fn watchable_state(&self) -> Rc<WatchableState> {
        crate::common::simple_object_watchable_state(self)
    }
}
