use liberty_engine::mathematics::{Quaternion, Vector};

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct PhysicsBodyState {
    pub position: Vector,
    pub speed: Vector,
    pub rotation_speed_core_space: Vector,
    pub orientation: Quaternion,
    pub moving: bool,
}
