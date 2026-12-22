use std::any::Any;

use liberty_engine::mathematics::{Quaternion, Vector};

pub trait IPhysicsGolemUser: Any {
    fn predict(&self, delta_time: f32) -> (Vector, Vector, Quaternion);
}
