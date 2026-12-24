use std::cell::Cell;

use super::{BoundingSphere, EngineInstanceRef, IInstanceHandler};
use glam::{Affine3, Mat3, Vec3};

pub struct LocalInstanceHandler {
    transform: Cell<Affine3>,
    bounds: Cell<BoundingSphere>,
}

impl Default for LocalInstanceHandler {
    fn default() -> Self {
        Self::new()
    }
}

impl LocalInstanceHandler {
    pub fn new() -> LocalInstanceHandler {
        LocalInstanceHandler {
            transform: Cell::new(Affine3::IDENTITY),
            bounds: Cell::new(BoundingSphere::default()),
        }
    }
}

impl IInstanceHandler for LocalInstanceHandler {
    fn bounds(&self) -> BoundingSphere {
        self.bounds.get()
    }

    fn set_bounds(&self, bounds: BoundingSphere) {
        self.bounds.set(bounds);
    }

    fn initialize_instance(&self, _instance: &EngineInstanceRef) {
        self.transform.set(Affine3::IDENTITY);
        self.bounds.set(BoundingSphere::default());
    }

    fn create_instance(&self) {}

    fn destroy_instance(&self) {}

    fn set_position(&self, position: Vec3) {
        let mut transform = self.transform.get();
        transform.translation = position;
        self.transform.set(transform);
    }

    fn get_position(&self) -> Vec3 {
        self.transform.get().translation
    }

    fn set_orientation(&self, orientation: Mat3) {
        let mut transform = self.transform.get();
        transform.matrix3 = orientation;
        self.transform.set(transform);
    }

    fn get_orientation(&self) -> Mat3 {
        self.transform.get().matrix3
    }

    fn set_transform(&self, transform: Affine3) {
        self.transform.set(transform);
    }

    fn get_transform(&self) -> Affine3 {
        self.transform.get()
    }

    fn joint_changed(&self) -> bool {
        false
    }
}
