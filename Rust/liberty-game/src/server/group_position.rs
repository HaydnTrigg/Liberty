use crate::common::BaseId;
use crate::common::SystemId;
use liberty_engine::mathematics::Vector;

#[derive(Clone, Copy, Default)]
pub struct GroupPosition {
    pub position: Vector,
    pub base_2: BaseId,
    pub system: SystemId,
    pub reputation: i32,
}

impl GroupPosition {
    pub fn new() -> Self {
        Self {
            position: Vector::new(0.0, 0.0, 0.0),
            base_2: BaseId::none(),
            system: SystemId::none(),
            reputation: 0,
        }
    }
}
