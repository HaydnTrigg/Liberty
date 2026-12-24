use glam::{Quat, Vec3};

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct PhysicsBodyState {
    pub position: Vec3,
    pub speed: Vec3,
    pub rotation_speed_core_space: Vec3,
    pub orientation: Quat,
    pub moving: bool,
}
