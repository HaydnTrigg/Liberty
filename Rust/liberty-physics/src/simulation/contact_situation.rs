use std::cell::Cell;

use crate::collisions::*;
use crate::simulation::*;
use crate::utility::*;

#[derive(Default)]
pub struct ContactSituation {
    pub surface_normal: Cell<FloatPoint>,
    pub speed: Cell<FloatPoint>,
    pub contact_point_world_space: Cell<FloatPoint>,
    pub objects: [OptLink<RealObject>; 2],
    pub compact_edges: [OptLink<CompactEdge>; 2],
    pub materials: [OptLink<Material>; 2],
}

impl ContactSituation {
    pub fn new() -> ContactSituation {
        ContactSituation::default()
    }
}
