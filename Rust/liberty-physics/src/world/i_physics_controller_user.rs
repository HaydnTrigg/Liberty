use std::any::Any;

pub trait IPhysicsControllerUser: Any {
    fn simulate(&self, delta_time: f32);
}
