use crate::world::CollisionGroup;
use glam::{Quat, Vec3};

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct PhysicsPhantomParameters {
    pub position: Vec3,
    pub orientation: Quat,
    pub group: CollisionGroup,
    pub unmovable: bool,
    pub full_collision: bool,
}
