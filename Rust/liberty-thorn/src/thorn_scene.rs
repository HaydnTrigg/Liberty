use std::cell::Cell;

use crate::Axis;
use glam::Affine3;

pub(crate) struct ThornScene {
    pub(crate) transform: Cell<Affine3>,
    pub(crate) up_axis: Cell<Axis>,
    pub(crate) front_axis: Cell<Axis>,
}

impl ThornScene {
    pub(crate) fn new() -> ThornScene {
        ThornScene {
            transform: Cell::new(Affine3::IDENTITY),
            up_axis: Cell::new(Axis::X),
            front_axis: Cell::new(Axis::X),
        }
    }
}
