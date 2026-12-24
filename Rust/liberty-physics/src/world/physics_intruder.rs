use std::rc::Rc;

use crate::world::IPhysicsObjectUser;
use glam::Vec3;

#[derive(Clone, Default)]
pub struct PhysicsIntruder {
    pub user: Option<Rc<dyn IPhysicsObjectUser>>,
    pub closest_point: Vec3,
    pub squared_distance: f32,
}
