use liberty_engine::mathematics::{Quaternion, Vector};

use crate::world::CollisionGroup;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct PhysicsPhantomParameters {
    pub position: Vector,
    pub orientation: Quaternion,
    pub group: CollisionGroup,
    pub unmovable: bool,
    pub full_collision: bool,
}
