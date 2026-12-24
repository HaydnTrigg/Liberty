use std::rc::Rc;

use crate::world::IPhysicsObjectUser;
use glam::Vec3;

#[derive(Clone, Default)]
pub struct PhysicsRayHit {
    pub user: Option<Rc<dyn IPhysicsObjectUser>>,
    pub distance: f32,
    pub normal_object_space: Vec3,
    pub part: u32,
}
