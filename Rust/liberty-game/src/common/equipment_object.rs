use crate::common::EngineObject;
use crate::common::EngineObjectBase;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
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
pub struct EquipmentObject {
    pub this: Weak<Self>,
    pub base: GameObjectBase,
}

impl EquipmentObject {
    pub fn new(object_class: GameObjectClass) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameObjectBase::new(object_class),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl EngineObject for EquipmentObject {
    fn engine_object_base(&self) -> &EngineObjectBase {
        &self.base.base
    }
    fn engine_object_rc(&self) -> Rc<dyn EngineObject> {
        self.rc()
    }
    fn destruct(&self) {
        crate::common::game_object_destruct(self)
    }
}

impl GameObject for EquipmentObject {
    fn game_object_base(&self) -> &GameObjectBase {
        &self.base
    }
    fn game_object_rc(&self) -> Rc<dyn GameObject> {
        self.rc()
    }
}

impl IInstanceHandler for EquipmentObject {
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

impl IPhysicsObjectUser for EquipmentObject {
    fn has_part(&self, part: u32) -> bool {
        crate::common::game_object_has_part(self, part)
    }
}
