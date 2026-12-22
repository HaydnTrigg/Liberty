use std::cell::Cell;
use std::rc::Rc;

use crate::collisions::CompactLedge;
use crate::simulation::RealObject;
use crate::utility::{FloatPoint, Link, OptLink};

pub struct RayHit {
    pub hit_surface_direction_object_space: Cell<FloatPoint>,
    pub hit_real_object: Link<RealObject>,
    pub hit_compact_ledge: OptLink<CompactLedge>,
    pub hit_distance: Cell<f32>,
}

impl RayHit {
    pub fn new(hit_real_object: Rc<RealObject>) -> Rc<RayHit> {
        Rc::new(RayHit {
            hit_surface_direction_object_space: Cell::new(FloatPoint::default()),
            hit_real_object: Link::new(hit_real_object),
            hit_compact_ledge: OptLink::none(),
            hit_distance: Cell::new(0.0),
        })
    }
}
