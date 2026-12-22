use std::rc::Rc;

use crate::collisions::Collision;

pub trait ICollisionDelegator {
    fn collision_is_going_to_be_deleted_event(&self, collision: &Rc<dyn Collision>);

    fn change_spawned_min_distance_count(&self, change: i32) {
        let _ = change;
    }

    fn get_spawned_min_distance_count(&self) -> i32 {
        -1
    }

    fn as_collision(&self) -> Option<Rc<dyn Collision>> {
        None
    }
}
