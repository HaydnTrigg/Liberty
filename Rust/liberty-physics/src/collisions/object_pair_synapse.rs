use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::collisions::ObjectPairWatcher;
use crate::simulation::{HullElementType, HullListener, RealObject};
use crate::utility::{NumericLimits, WeakLink};

pub struct ObjectPairSynapse {
    this: Weak<ObjectPairSynapse>,
    pub min_list_index: Cell<u32>,
    pub real_object: Rc<RealObject>,
    pub watcher: WeakLink<ObjectPairWatcher>,
}

impl ObjectPairSynapse {
    pub fn rc(&self) -> Rc<ObjectPairSynapse> {
        self.this.upgrade().unwrap()
    }

    pub fn delete(&self) {
        self.real_object.hull_manager.remove_synapse(self);
    }

    pub fn new(
        watcher: &Rc<ObjectPairWatcher>,
        real_object: &Rc<RealObject>,
    ) -> Rc<ObjectPairSynapse> {
        let synapse = Rc::new_cyclic(|this| ObjectPairSynapse {
            this: this.clone(),
            min_list_index: Cell::new(0),
            real_object: real_object.clone(),
            watcher: WeakLink::new(watcher),
        });
        let hull_manager = &real_object.hull_manager;
        hull_manager.insert_synapse(
            synapse.clone(),
            real_object.environment.get().current_time.get(),
            NumericLimits::FLOAT_MAX,
        );
        synapse
    }
}

impl HullListener for ObjectPairSynapse {
    fn min_list_index(&self) -> u32 {
        self.min_list_index.get()
    }

    fn set_min_list_index(&self, index: u32) {
        self.min_list_index.set(index);
    }

    fn get_hull_element_type(&self) -> HullElementType {
        HullElementType::ObjectPairWatcher
    }

    fn hull_limit_exceeded_event(&self, hull_intrusion_value: f32) {
        let _ = hull_intrusion_value;
        self.watcher.get().hull_limit_exceeded_event();
    }

    fn hull_manager_is_going_to_be_deleted_event(&self) {
        self.watcher
            .get()
            .hull_manager_is_going_to_be_deleted_event();
    }
}
