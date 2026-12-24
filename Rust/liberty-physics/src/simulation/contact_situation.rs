use std::cell::Cell;

use crate::collisions::*;
use crate::simulation::*;
use crate::utility::*;
use glam::Vec3;

#[derive(Default)]
pub struct ContactSituation {
    pub surface_normal: Cell<Vec3>,
    pub speed: Cell<Vec3>,
    pub contact_point_world_space: Cell<Vec3>,
    pub objects: [OptLink<RealObject>; 2],
    pub compact_edges: [OptLink<CompactEdge>; 2],
    pub materials: [OptLink<Material>; 2],
}

impl ContactSituation {
    pub fn new() -> ContactSituation {
        ContactSituation::default()
    }
}
