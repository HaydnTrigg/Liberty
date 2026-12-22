use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use crate::collisions::{CompactLedge, RayHit};
use crate::simulation::RealObject;
use crate::utility::{FloatPoint, MinHash};

pub struct RaySolverMinHash {
    this: Weak<RaySolverMinHash>,
    pub ray_start_point: Cell<FloatPoint>,
    pub ray_end_point: Cell<FloatPoint>,
    pub ray_center_point: Cell<FloatPoint>,
    pub ray_direction: Cell<FloatPoint>,
    pub ray_length: Cell<f32>,
    pub result_min_hash: RefCell<MinHash<Rc<RayHit>>>,
    hits: RefCell<Vec<Option<Rc<RayHit>>>>,
}

impl RaySolverMinHash {
    pub fn rc(&self) -> Rc<RaySolverMinHash> {
        self.this.upgrade().unwrap()
    }

    pub fn new(hits: Vec<Option<Rc<RayHit>>>) -> Rc<RaySolverMinHash> {
        Rc::new_cyclic(|this| RaySolverMinHash {
            this: this.clone(),
            ray_start_point: Cell::new(FloatPoint::default()),
            ray_end_point: Cell::new(FloatPoint::default()),
            ray_center_point: Cell::new(FloatPoint::default()),
            ray_direction: Cell::new(FloatPoint::default()),
            ray_length: Cell::new(0.0),
            result_min_hash: RefCell::new(MinHash::new(8)),
            hits: RefCell::new(hits),
        })
    }

    pub fn reset(&self, start: &FloatPoint, normalized_direction: &FloatPoint, length: f32) {
        self.base_reset(start, normalized_direction, length);
        self.result_min_hash.borrow_mut().clear();
    }

    pub fn add_hit_object(
        &self,
        real_object: &Rc<RealObject>,
        compact_ledge: Option<&Rc<CompactLedge>>,
        hit_distance: f32,
        hit_surface_direction_object_space: &mut FloatPoint,
    ) {
        let element_count = self.result_min_hash.borrow().element_count;
        if element_count >= Self::MAX_RAY_HITS {
            return;
        }

        let ray_hit = self.hits.borrow_mut()[element_count as usize]
            .get_or_insert_with(|| RayHit::new(real_object.clone()))
            .clone();
        ray_hit.hit_real_object.set(real_object.clone());
        ray_hit.hit_compact_ledge.set(compact_ledge.cloned());
        let mut hit_surface_direction = ray_hit.hit_surface_direction_object_space.get();
        hit_surface_direction.set(hit_surface_direction_object_space);
        ray_hit
            .hit_surface_direction_object_space
            .set(hit_surface_direction);
        ray_hit.hit_distance.set(hit_distance);

        self.result_min_hash.borrow_mut().add(ray_hit, hit_distance);
    }
}
