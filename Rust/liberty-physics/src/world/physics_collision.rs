use std::rc::Rc;

use liberty_engine::mathematics::Vector;

use crate::world::IPhysicsObjectUser;

#[derive(Clone, Default)]
pub struct PhysicsCollision {
    pub first_user: Option<Rc<dyn IPhysicsObjectUser>>,
    pub second_user: Option<Rc<dyn IPhysicsObjectUser>>,
    pub first_part: u32,
    pub second_part: u32,
    pub position: Vector,
    pub normal: Vector,
    pub speed: Vector,
}
