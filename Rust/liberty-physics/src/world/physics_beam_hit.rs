use std::rc::Rc;

use liberty_engine::mathematics::Vector;

use crate::world::IPhysicsObjectUser;

#[derive(Clone, Default)]
pub struct PhysicsBeamHit {
    pub user: Option<Rc<dyn IPhysicsObjectUser>>,
    pub part: u32,
    pub distance: f32,
    pub normal_world_space: Vector,
    pub surface_speed_world_space: Vector,
}
