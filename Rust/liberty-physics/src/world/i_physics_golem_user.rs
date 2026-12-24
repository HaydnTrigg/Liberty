use glam::{Quat, Vec3};
use std::any::Any;

pub trait IPhysicsGolemUser: Any {
    fn predict(&self, delta_time: f32) -> (Vec3, Vec3, Quat);
}
