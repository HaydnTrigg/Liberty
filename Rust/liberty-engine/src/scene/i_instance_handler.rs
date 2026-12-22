use super::EngineInstanceRef;
use crate::mathematics::{Matrix3, Transform, Vector};

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct BoundingSphere {
    pub radius: f32,
    pub center: Vector,
}

impl BoundingSphere {
    pub const fn new(radius: f32, center: Vector) -> BoundingSphere {
        BoundingSphere { radius, center }
    }
}

pub trait IInstanceHandler {
    fn bounds(&self) -> BoundingSphere;

    fn set_bounds(&self, bounds: BoundingSphere);

    fn initialize_instance(&self, instance: &EngineInstanceRef);

    fn create_instance(&self);

    fn destroy_instance(&self);

    fn set_position(&self, position: Vector);

    fn get_position(&self) -> Vector;

    fn set_orientation(&self, orientation: Matrix3);

    fn get_orientation(&self) -> Matrix3;

    fn set_transform(&self, transform: Transform);

    fn get_transform(&self) -> Transform;

    fn joint_changed(&self) -> bool;
}
