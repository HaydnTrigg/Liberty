use std::cell::Cell;

use liberty_engine::mathematics::Transform;

use crate::Axis;

pub(crate) struct ThornScene {
    pub(crate) transform: Cell<Transform>,
    pub(crate) up_axis: Cell<Axis>,
    pub(crate) front_axis: Cell<Axis>,
}

impl ThornScene {
    pub(crate) fn new() -> ThornScene {
        ThornScene {
            transform: Cell::new(Transform::identity()),
            up_axis: Cell::new(Axis::X),
            front_axis: Cell::new(Axis::X),
        }
    }
}
