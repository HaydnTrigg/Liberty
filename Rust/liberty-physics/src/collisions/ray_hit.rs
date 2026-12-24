use std::cell::Cell;
use std::rc::Rc;

use crate::collisions::CompactLedge;
use crate::simulation::RealObject;
use crate::utility::{Link, OptLink};
use glam::Vec3;

pub struct RayHit {
    pub hit_surface_direction_object_space: Cell<Vec3>,
    pub hit_real_object: Link<RealObject>,
    pub hit_compact_ledge: OptLink<CompactLedge>,
    pub hit_distance: Cell<f32>,
}

impl RayHit {
    pub fn new(hit_real_object: Rc<RealObject>) -> Rc<RayHit> {
        Rc::new(RayHit {
            hit_surface_direction_object_space: Cell::new(Vec3::default()),
            hit_real_object: Link::new(hit_real_object),
            hit_compact_ledge: OptLink::none(),
            hit_distance: Cell::new(0.0),
        })
    }
}
