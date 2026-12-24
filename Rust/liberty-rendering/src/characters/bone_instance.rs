use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_engine::scene::{BoundingSphere, EngineInstanceRef, IInstanceHandler};

use super::BoneArchetype;
use glam::{Affine3, Mat3, Vec3};

pub struct BoneInstance {
    instance: RefCell<Option<EngineInstanceRef>>,
    archetype: RefCell<Option<Rc<BoneArchetype>>>,
    transform: Cell<Affine3>,
    tracked: Cell<bool>,
    changed: Cell<bool>,
    skin: Cell<Affine3>,
}

impl BoneInstance {
    pub fn new() -> BoneInstance {
        BoneInstance {
            instance: RefCell::new(None),
            archetype: RefCell::new(None),
            transform: Cell::new(Affine3::default()),
            tracked: Cell::new(false),
            changed: Cell::new(false),
            skin: Cell::new(Affine3::default()),
        }
    }

    pub fn instance(&self) -> Option<EngineInstanceRef> {
        self.instance.borrow().clone()
    }

    pub fn set_instance(&self, value: Option<EngineInstanceRef>) {
        *self.instance.borrow_mut() = value;
    }

    pub fn archetype(&self) -> Rc<BoneArchetype> {
        self.archetype
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The bone instance is attached to no bone."))
    }

    pub fn set_archetype(&self, value: Option<Rc<BoneArchetype>>) {
        *self.archetype.borrow_mut() = value;
    }

    pub fn transform(&self) -> Affine3 {
        self.transform.get()
    }

    pub fn set_transform_field(&self, value: Affine3) {
        self.transform.set(value);
    }

    pub fn tracked(&self) -> bool {
        self.tracked.get()
    }

    pub fn set_tracked(&self, value: bool) {
        self.tracked.set(value);
    }

    pub fn changed(&self) -> bool {
        self.changed.get()
    }

    pub fn set_changed(&self, value: bool) {
        self.changed.set(value);
    }

    pub fn skin(&self) -> Affine3 {
        self.skin.get()
    }

    pub fn set_skin(&self, value: Affine3) {
        self.skin.set(value);
    }

    pub fn update(&self, world_to_root: &Affine3) {
        self.skin
            .set(*world_to_root * (self.transform.get() * self.archetype().bone_to_root()));
    }
}

impl Default for BoneInstance {
    fn default() -> Self {
        BoneInstance::new()
    }
}

impl IInstanceHandler for BoneInstance {
    fn bounds(&self) -> BoundingSphere {
        BoundingSphere::default()
    }

    fn set_bounds(&self, _bounds: BoundingSphere) {}

    fn initialize_instance(&self, instance: &EngineInstanceRef) {
        *self.instance.borrow_mut() = Some(instance.clone());
    }

    fn create_instance(&self) {}

    fn destroy_instance(&self) {}

    fn set_position(&self, position: Vec3) {
        let mut transform = self.transform.get();
        transform.translation = position;
        self.transform.set(transform);
        if self.tracked.get() {
            self.changed.set(true);
        }
    }

    fn get_position(&self) -> Vec3 {
        self.transform.get().translation
    }

    fn set_orientation(&self, orientation: Mat3) {
        let mut transform = self.transform.get();
        transform.matrix3 = orientation;
        self.transform.set(transform);
        if self.tracked.get() {
            self.changed.set(true);
        }
    }

    fn get_orientation(&self) -> Mat3 {
        self.transform.get().matrix3
    }

    fn set_transform(&self, transform: Affine3) {
        self.transform.set(transform);
        if self.tracked.get() {
            self.changed.set(true);
        }
    }

    fn get_transform(&self) -> Affine3 {
        self.transform.get()
    }

    fn joint_changed(&self) -> bool {
        if self.changed.get() {
            return false;
        }
        self.changed.set(true);
        !self.tracked.get()
    }
}
