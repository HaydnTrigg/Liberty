use crate::common::ObjectId;
use crate::common::SystemId;
use liberty_engine::mathematics::Vector;

#[derive(Clone, Copy, Default)]
pub struct BestPathWaypoint {
    pub position: Vector,
    pub object: ObjectId,
    pub system: SystemId,
}

impl BestPathWaypoint {
    pub fn new() -> Self {
        Self {
            position: Vector::new(0.0, 0.0, 0.0),
            object: ObjectId::none(),
            system: SystemId::none(),
        }
    }
}
