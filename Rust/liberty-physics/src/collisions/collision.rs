use std::cell::Cell;
use std::rc::Rc;

use crate::collisions::{CompactLedge, ICollisionDelegator, MinDistance};
use crate::simulation::{RealObject, TimeEvent};
use crate::utility::IIndexedVectorListElement;

pub struct CollisionBase {
    pub delegator: Rc<dyn ICollisionDelegator>,
    pub indexed_vector_indices: Cell<[i32; 2]>,
}

impl CollisionBase {
    pub fn new(delegator: Rc<dyn ICollisionDelegator>) -> CollisionBase {
        CollisionBase {
            delegator,
            indexed_vector_indices: Cell::new([-1, -1]),
        }
    }

    pub fn get_index_in_list(&self, side: i32) -> i32 {
        self.indexed_vector_indices.get()[side as usize]
    }

    pub fn set_index_in_list(&self, old_index: i32, new_index: i32) {
        let mut indices = self.indexed_vector_indices.get();
        if indices[0] == old_index {
            indices[0] = new_index;
        } else {
            indices[1] = new_index;
        }
        self.indexed_vector_indices.set(indices);
    }

    pub fn delete(collision: &dyn Collision) {
        let address = collision as *const dyn Collision as *const ();
        if MinDistance::current_impact_min_distance()
            .is_some_and(|held| Rc::as_ptr(&held) as *const () == address)
        {
            MinDistance::set_current_impact_min_distance(None);
        }
        if MinDistance::delete_after_impact()
            .is_some_and(|held| Rc::as_ptr(&held) as *const () == address)
        {
            MinDistance::set_delete_after_impact(None);
        }
    }
}

pub trait Collision: TimeEvent + IIndexedVectorListElement {
    fn collision_base(&self) -> &CollisionBase;

    fn get_objects(&self) -> [Rc<RealObject>; 2];

    fn get_ledges(&self) -> [Option<Rc<CompactLedge>>; 2];

    fn delegator_is_going_to_be_deleted_event(&self) {
        self.delete();
    }

    fn delete(&self);

    fn delegator(&self) -> Rc<dyn ICollisionDelegator> {
        self.collision_base().delegator.clone()
    }

    fn as_min_distance(&self) -> Option<Rc<MinDistance>> {
        None
    }
}
