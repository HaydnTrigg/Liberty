use std::rc::Rc;

use crate::world::IPhysicsObjectUser;
use glam::Vec3;

#[derive(Clone, Default)]
pub struct PhysicsBeamHit {
    pub user: Option<Rc<dyn IPhysicsObjectUser>>,
    pub part: u32,
    pub distance: f32,
    pub normal_world_space: Vec3,
    pub surface_speed_world_space: Vec3,
}
