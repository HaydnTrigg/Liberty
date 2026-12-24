use super::EngineInstanceRef;
use glam::{Affine3, Mat3, Vec3};

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct BoundingSphere {
    pub radius: f32,
    pub center: Vec3,
}

impl BoundingSphere {
    pub const fn new(radius: f32, center: Vec3) -> BoundingSphere {
        BoundingSphere { radius, center }
    }
}

pub trait IInstanceHandler {
    fn bounds(&self) -> BoundingSphere;

    fn set_bounds(&self, bounds: BoundingSphere);

    fn initialize_instance(&self, instance: &EngineInstanceRef);

    fn create_instance(&self);

    fn destroy_instance(&self);

    fn set_position(&self, position: Vec3);

    fn get_position(&self) -> Vec3;

    fn set_orientation(&self, orientation: Mat3);

    fn get_orientation(&self) -> Mat3;

    fn set_transform(&self, transform: Affine3);

    fn get_transform(&self) -> Affine3;

    fn joint_changed(&self) -> bool;
}
