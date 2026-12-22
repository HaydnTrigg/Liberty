use std::rc::{Rc, Weak};

use crate::collisions::{Collision, ICollisionDelegator, MinDistance, ObjectPairWatcher};
use crate::simulation::RealObject;

pub struct MinDistanceDelegatorRoot {
    this: Weak<MinDistanceDelegatorRoot>,
}

impl MinDistanceDelegatorRoot {
    pub fn new() -> Rc<MinDistanceDelegatorRoot> {
        Rc::new_cyclic(|this| MinDistanceDelegatorRoot { this: this.clone() })
    }

    pub fn rc(&self) -> Rc<MinDistanceDelegatorRoot> {
        self.this.upgrade().unwrap()
    }

    pub fn object_is_removed_from_collision_detection(&self, real_object: &Rc<RealObject>) {
        let octree_element = real_object.required_octree_entry();
        let mut collision_index = octree_element.object_pair_collisions.borrow().count() - 1;
        while collision_index >= 0 {
            let collision = octree_element
                .object_pair_collisions
                .borrow()
                .get(collision_index);
            collision.delegator_is_going_to_be_deleted_event();
            collision_index -= 1;
        }
    }

    pub fn delegate_collisions_for_object(
        &self,
        base_object: &Rc<RealObject>,
        colliding_object: &Rc<RealObject>,
    ) -> Rc<dyn Collision> {
        let collision: Rc<dyn Collision>;
        let base_ledge = base_object.surface_manager.get_single_convex();
        let colliding_ledge = colliding_object.surface_manager.get_single_convex();

        if let (Some(base_ledge), Some(colliding_ledge)) = (&base_ledge, &colliding_ledge) {
            let base_triangle = base_ledge.first_triangle();
            let colliding_triangle = colliding_ledge.first_triangle();

            let environment = base_object.environment.get();

            let min_distance = if !base_ledge.is_terminal() || !colliding_ledge.is_terminal() {
                MinDistance::new_recursive(&environment, self.rc())
            } else {
                MinDistance::new(&environment, self.rc())
            };
            min_distance.initialize_min_distance(
                base_object,
                colliding_object,
                &base_triangle.first_edge(),
                &colliding_triangle.first_edge(),
            );
            collision = min_distance;
        } else {
            collision = ObjectPairWatcher::new(self.rc(), base_object, colliding_object);
        }

        let base_octree_element = base_object.required_octree_entry();
        let colliding_octree_element = colliding_object.required_octree_entry();
        base_octree_element.add_object_pair_collision(collision.clone());
        colliding_octree_element.add_object_pair_collision(collision.clone());
        collision
    }
}

impl ICollisionDelegator for MinDistanceDelegatorRoot {
    fn collision_is_going_to_be_deleted_event(&self, collision: &Rc<dyn Collision>) {
        let objects = collision.get_objects();
        let first_octree_element = objects[0].required_octree_entry();
        let second_octree_element = objects[1].required_octree_entry();
        first_octree_element.remove_object_pair_collision(collision);
        second_octree_element.remove_object_pair_collision(collision);
    }
}
