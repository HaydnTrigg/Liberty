use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use crate::collisions::{Collision, OctreeNode};
use crate::simulation::{HullElementType, HullListener, RealObject};
use crate::utility::{FloatPoint, IndexedVectorList, OptLink, OptWeakLink, WeakLink};

pub struct OctreeElement {
    this: Weak<OctreeElement>,
    pub min_list_index: Cell<u32>,
    pub node: OptLink<OctreeNode>,
    pub hull_manager: OptWeakLink<RealObject>,
    pub center: Cell<FloatPoint>,
    pub radius: Cell<f32>,
    pub real_object: WeakLink<RealObject>,
    pub object_pair_collisions: RefCell<IndexedVectorList<Rc<dyn Collision>>>,
}

impl OctreeElement {
    pub fn rc(&self) -> Rc<OctreeElement> {
        self.this.upgrade().unwrap()
    }

    pub fn new(real_object: &Rc<RealObject>) -> Rc<OctreeElement> {
        Rc::new_cyclic(|this| OctreeElement {
            this: this.clone(),
            min_list_index: Cell::new(0),
            node: OptLink::none(),
            hull_manager: OptWeakLink::none(),
            center: Cell::new(FloatPoint::default()),
            radius: Cell::new(-1.0f32),
            real_object: WeakLink::new(real_object),
            object_pair_collisions: RefCell::new(IndexedVectorList::new(16)),
        })
    }

    pub fn delete(&self) {
        if let Some(hull_manager) = self.hull_manager.get() {
            hull_manager.hull_manager.remove_synapse(self);
            self.hull_manager.set(None);
        }
        let real_object = self.real_object.get();
        real_object
            .environment
            .get()
            .collision_delegator_root
            .object_is_removed_from_collision_detection(&real_object);
        real_object
            .environment
            .get()
            .octree_manager
            .remove_octree_element(&self.rc());
    }

    pub fn add_to_hull_manager(&self, hull_manager: &Rc<RealObject>, hull_time: f32) {
        let current_time = self.real_object.get().environment.get().current_time.get();
        if let Some(existing_hull_manager) = self.hull_manager.get() {
            existing_hull_manager
                .hull_manager
                .update_synapse(self.rc(), current_time, hull_time);
            return;
        }
        self.hull_manager.set(Some(hull_manager.clone()));
        hull_manager
            .hull_manager
            .insert_synapse(self.rc(), current_time, hull_time);
    }

    pub fn add_object_pair_collision(&self, collision: Rc<dyn Collision>) {
        self.object_pair_collisions.borrow_mut().add(collision);
    }

    pub fn remove_object_pair_collision(&self, collision: &Rc<dyn Collision>) {
        self.object_pair_collisions
            .borrow_mut()
            .remove_and_allow_resort(collision);
    }
}

impl HullListener for OctreeElement {
    fn min_list_index(&self) -> u32 {
        self.min_list_index.get()
    }

    fn set_min_list_index(&self, index: u32) {
        self.min_list_index.set(index);
    }

    fn get_hull_element_type(&self) -> HullElementType {
        HullElementType::ObjectPairConnector
    }

    fn hull_manager_is_going_to_be_deleted_event(&self) {
        self.delete();
    }

    fn hull_limit_exceeded_event(&self, hull_intrusion_value: f32) {
        let _ = hull_intrusion_value;
        let real_object = self.real_object.get();
        real_object
            .environment
            .get()
            .min_distance_manager
            .get()
            .recheck_octree_element(&real_object);
    }
}
