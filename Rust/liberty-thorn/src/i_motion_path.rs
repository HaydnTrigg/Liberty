use glam::{Quat, Vec3};

pub trait IMotionPath {
    fn get_position(&self, progress: f32, position: &mut Vec3) -> bool;

    fn get_orientation(&self, progress: f32, orientation: &mut Quat) -> bool;

    fn get_tangent(&self, progress: f32, tangent: &mut Vec3) -> bool;
}
