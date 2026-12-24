use crate::common::ObjectId;
use crate::common::SystemId;
use glam::Vec3;

#[derive(Clone, Copy, Default)]
pub struct BestPathWaypoint {
    pub position: Vec3,
    pub object: ObjectId,
    pub system: SystemId,
}

impl BestPathWaypoint {
    pub fn new() -> Self {
        Self {
            position: Vec3::new(0.0, 0.0, 0.0),
            object: ObjectId::none(),
            system: SystemId::none(),
        }
    }
}
