use std::rc::Rc;

use crate::world::IPhysicsObjectUser;
use glam::Vec3;

#[derive(Clone, Default)]
pub struct PhysicsCollision {
    pub first_user: Option<Rc<dyn IPhysicsObjectUser>>,
    pub second_user: Option<Rc<dyn IPhysicsObjectUser>>,
    pub first_part: u32,
    pub second_part: u32,
    pub position: Vec3,
    pub normal: Vec3,
    pub speed: Vec3,
}
