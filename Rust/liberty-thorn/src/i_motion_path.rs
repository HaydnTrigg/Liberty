use liberty_engine::mathematics::{Quaternion, Vector};

pub trait IMotionPath {
    fn get_position(&self, progress: f32, position: &mut Vector) -> bool;

    fn get_orientation(&self, progress: f32, orientation: &mut Quaternion) -> bool;

    fn get_tangent(&self, progress: f32, tangent: &mut Vector) -> bool;
}
