use std::rc::Rc;

use liberty_engine::mathematics::Vector;

use crate::world::IPhysicsObjectUser;

#[derive(Clone, Default)]
pub struct PhysicsRayHit {
    pub user: Option<Rc<dyn IPhysicsObjectUser>>,
    pub distance: f32,
    pub normal_object_space: Vector,
    pub part: u32,
}
