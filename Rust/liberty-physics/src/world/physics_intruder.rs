use std::rc::Rc;

use liberty_engine::mathematics::Vector;

use crate::world::IPhysicsObjectUser;

#[derive(Clone, Default)]
pub struct PhysicsIntruder {
    pub user: Option<Rc<dyn IPhysicsObjectUser>>,
    pub closest_point: Vector,
    pub squared_distance: f32,
}
