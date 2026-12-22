use liberty_engine::mathematics::Vector;

use crate::world::CollisionGroup;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct PhysicsBodyParameters {
    pub mass: f32,
    pub linear_damping: f32,
    pub angular_damping: Vector,
    pub unmovable: bool,
    pub group: CollisionGroup,
    pub has_inertia: bool,
    pub inertia: Vector,
    pub mass_center_at_origin: bool,
}
