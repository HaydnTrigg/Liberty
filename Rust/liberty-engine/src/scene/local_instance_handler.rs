use std::cell::Cell;

use super::{BoundingSphere, EngineInstanceRef, IInstanceHandler};
use crate::mathematics::{Matrix3, Transform, Vector};

pub struct LocalInstanceHandler {
    transform: Cell<Transform>,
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
            transform: Cell::new(Transform::identity()),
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
        self.transform.set(Transform::identity());
        self.bounds.set(BoundingSphere::default());
    }

    fn create_instance(&self) {}

    fn destroy_instance(&self) {}

    fn set_position(&self, position: Vector) {
        let mut transform = self.transform.get();
        transform.translation = position;
        self.transform.set(transform);
    }

    fn get_position(&self) -> Vector {
        self.transform.get().translation
    }

    fn set_orientation(&self, orientation: Matrix3) {
        let mut transform = self.transform.get();
        transform.orientation = orientation;
        self.transform.set(transform);
    }

    fn get_orientation(&self) -> Matrix3 {
        self.transform.get().orientation
    }

    fn set_transform(&self, transform: Transform) {
        self.transform.set(transform);
    }

    fn get_transform(&self) -> Transform {
        self.transform.get()
    }

    fn joint_changed(&self) -> bool {
        false
    }
}
