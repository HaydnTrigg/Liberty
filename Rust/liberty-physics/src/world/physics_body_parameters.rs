use crate::world::CollisionGroup;
use glam::Vec3;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct PhysicsBodyParameters {
    pub mass: f32,
    pub linear_damping: f32,
    pub angular_damping: Vec3,
    pub unmovable: bool,
    pub group: CollisionGroup,
    pub has_inertia: bool,
    pub inertia: Vec3,
    pub mass_center_at_origin: bool,
}
