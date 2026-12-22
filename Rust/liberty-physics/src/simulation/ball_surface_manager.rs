use std::rc::{Rc, Weak};

use crate::collisions::*;
use crate::simulation::*;
use crate::utility::*;

pub struct BallSurfaceManager {
    this: Weak<BallSurfaceManager>,
    compact_ledge: Rc<CompactLedge>,
}

impl BallSurfaceManager {
    pub fn new() -> Rc<BallSurfaceManager> {
        let points: Rc<[FloatPoint]> = Rc::from(vec![FloatPoint::default(); 1]);
        let compact_ledge = CompactLedge::new_allocated(0, 1, points, 0);
        let mut edge_index = 0;
        while edge_index < 3 {
            let edge = compact_ledge.first_triangle().get_edge(edge_index);
            edge.set_opposite(&edge);
            edge_index += 1;
        }
        Rc::new_cyclic(|this| BallSurfaceManager {
            this: this.clone(),
            compact_ledge,
        })
    }

    pub fn rc(&self) -> Rc<BallSurfaceManager> {
        self.this.upgrade().unwrap()
    }
}

impl SurfaceManager for BallSurfaceManager {
    fn get_single_convex(&self) -> Option<Rc<CompactLedge>> {
        Some(self.compact_ledge.clone())
    }

    fn get_mass_center(&self, mass_center_out: &mut FloatPoint) {
        mass_center_out.set_to_zero();
    }

    fn get_radius_and_radius_deviation_to_given_center(
        &self,
        _center: &FloatPoint,
        _radius: &mut f32,
        _radius_deviation: &mut f32,
    ) {
        unreachable!()
    }

    fn get_rotation_inertia(&self, _rotation_inertia_out: &mut FloatPoint) {
        unreachable!()
    }

    fn get_all_ledges_within_radius(
        &self,
        observer_position_object_space: &FloatPoint,
        radius: f32,
        _root_ledge: Option<&Rc<CompactLedge>>,
        _other_reference_ledge: Option<&Rc<CompactLedge>>,
        resulting_ledges: &mut Vec<Rc<CompactLedge>>,
    ) {
        if observer_position_object_space.squared_length() > radius * radius {
            return;
        }
        resulting_ledges.push(self.compact_ledge.clone());
    }

    fn insert_all_ledges_hitting_ray(
        &self,
        _ray_solver: &Rc<RaySolver>,
        _real_object: &Rc<RealObject>,
    ) {
        unreachable!()
    }
}
