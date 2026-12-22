use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use crate::collisions::{
    Collision, CollisionBase, CompactLedge, ICollisionDelegator, MinDistanceManager, ObjectLedges,
    ObjectPairSynapse,
};
use crate::simulation::{PhysicsEnvironment, RealObject, TimeEvent};
use crate::utility::{IIndexedVectorListElement, IndexedVectorList, Link};

pub struct ObjectPairWatcher {
    this: Weak<ObjectPairWatcher>,
    pub collision: CollisionBase,
    pub min_list_index: Cell<i32>,
    synapses: [Link<ObjectPairSynapse>; 2],
    min_distances: RefCell<IndexedVectorList<Rc<dyn Collision>>>,
}

impl ObjectPairWatcher {
    pub fn rc(&self) -> Rc<ObjectPairWatcher> {
        self.this.upgrade().unwrap()
    }

    pub fn get_synapse(&self, synapse_index: i32) -> Rc<ObjectPairSynapse> {
        self.synapses[synapse_index as usize].get()
    }

    pub fn hull_limit_exceeded_event(&self) {
        let first_object = self.get_synapse(0).real_object.clone();
        let second_object = self.get_synapse(1).real_object.clone();

        let mut first_range = 0.0f32;
        let mut second_range = 0.0f32;
        let environment = first_object.environment.get();
        environment
            .range_manager
            .get()
            .get_collision_range_between_objects(
                &first_object,
                &second_object,
                &mut first_range,
                &mut second_range,
            );

        let delegator: Rc<dyn ICollisionDelegator> = self.rc();
        MinDistanceManager::create_exact_min_distances(
            ObjectLedges {
                object: &first_object,
                single_ledge: None,
                root_ledge: None,
            },
            ObjectLedges {
                object: &second_object,
                single_ledge: None,
                root_ledge: None,
            },
            first_range + second_range,
            &self.min_distances,
            &delegator,
        );
        let current_time = environment.current_time.get();
        first_object
            .hull_manager
            .update_synapse(self.get_synapse(0), current_time, first_range);
        second_object
            .hull_manager
            .update_synapse(self.get_synapse(1), current_time, second_range);
    }

    pub fn hull_manager_is_going_to_be_deleted_event(&self) {
        self.delete();
    }

    pub fn new(
        delegator: Rc<dyn ICollisionDelegator>,
        first_object: &Rc<RealObject>,
        second_object: &Rc<RealObject>,
    ) -> Rc<ObjectPairWatcher> {
        let watcher = Rc::new_cyclic(|this| ObjectPairWatcher {
            this: this.clone(),
            collision: CollisionBase::new(delegator),
            min_list_index: Cell::new(0),
            synapses: [Link::empty(), Link::empty()],
            min_distances: RefCell::new(IndexedVectorList::new(8)),
        });
        watcher.synapses[0].set(ObjectPairSynapse::new(&watcher, first_object));
        watcher.synapses[1].set(ObjectPairSynapse::new(&watcher, second_object));
        watcher.hull_limit_exceeded_event();
        watcher
    }
}

impl TimeEvent for ObjectPairWatcher {
    fn min_list_index(&self) -> i32 {
        self.min_list_index.get()
    }

    fn set_min_list_index(&self, index: i32) {
        self.min_list_index.set(index);
    }

    fn simulate_time_event(&self, environment: &Rc<PhysicsEnvironment>) {
        let _ = environment;
        unreachable!()
    }
}

impl IIndexedVectorListElement for ObjectPairWatcher {
    fn get_index_in_list(&self, list_slot: i32) -> i32 {
        self.collision.get_index_in_list(list_slot)
    }

    fn set_index_in_list(&self, old_index: i32, new_index: i32) {
        self.collision.set_index_in_list(old_index, new_index);
    }
}

impl Collision for ObjectPairWatcher {
    fn collision_base(&self) -> &CollisionBase {
        &self.collision
    }

    fn get_objects(&self) -> [Rc<RealObject>; 2] {
        [
            self.get_synapse(0).real_object.clone(),
            self.get_synapse(1).real_object.clone(),
        ]
    }

    fn get_ledges(&self) -> [Option<Rc<CompactLedge>>; 2] {
        [None, None]
    }

    fn delete(&self) {
        let mut collision_index = self.min_distances.borrow().count() - 1;
        while collision_index >= 0 {
            let collision = self.min_distances.borrow().get(collision_index);
            collision.delete();
            collision_index -= 1;
        }
        let this: Rc<dyn Collision> = self.rc();
        self.collision
            .delegator
            .collision_is_going_to_be_deleted_event(&this);
        self.synapses[1].get().delete();
        self.synapses[0].get().delete();
        CollisionBase::delete(self);
    }
}

impl ICollisionDelegator for ObjectPairWatcher {
    fn collision_is_going_to_be_deleted_event(&self, collision: &Rc<dyn Collision>) {
        self.min_distances
            .borrow_mut()
            .remove_and_allow_resort(collision);
    }

    fn as_collision(&self) -> Option<Rc<dyn Collision>> {
        Some(self.rc())
    }
}
