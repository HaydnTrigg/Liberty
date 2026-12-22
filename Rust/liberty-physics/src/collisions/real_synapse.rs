use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::collisions::{Collision, CompactEdge, MinDistance, SynapsePolygonStatus};
use crate::simulation::{HullElementType, HullListener, RealObject};
use crate::utility::{OptLink, OptWeakLink, WeakLink};

pub struct RealSynapse {
    this: Weak<RealSynapse>,
    pub min_list_index: Cell<u32>,
    pub next: OptLink<RealSynapse>,
    pub previous: OptWeakLink<RealSynapse>,
    pub(crate) linked_object: OptLink<RealObject>,
    pub(crate) edge: OptLink<CompactEdge>,
    pub(crate) owner_min_distance: WeakLink<MinDistance>,
    pub status: Cell<SynapsePolygonStatus>,
}

impl RealSynapse {
    pub fn rc(&self) -> Rc<RealSynapse> {
        self.this.upgrade().unwrap()
    }

    pub fn update_synapse(&self, edge: &Rc<CompactEdge>, status: SynapsePolygonStatus) {
        self.set_edge(edge.clone());
        self.status.set(status);
    }

    pub fn new(owner_min_distance: &Weak<MinDistance>) -> Rc<RealSynapse> {
        Rc::new_cyclic(|this| RealSynapse {
            this: this.clone(),
            min_list_index: Cell::new(0),
            next: OptLink::none(),
            previous: OptWeakLink::none(),
            linked_object: OptLink::none(),
            edge: OptLink::none(),
            owner_min_distance: WeakLink::from_weak(owner_min_distance.clone()),
            status: Cell::new(SynapsePolygonStatus::Point),
        })
    }

    pub fn initialize_synapse(
        &self,
        object_to_link: &Rc<RealObject>,
        edge: &Rc<CompactEdge>,
        status: SynapsePolygonStatus,
    ) {
        self.initialize_synapse_real(object_to_link);
        self.update_synapse(edge, status);
    }

    pub fn get_next(&self) -> Option<Rc<RealSynapse>> {
        self.next.get()
    }

    pub fn get_min_distance(&self) -> Rc<MinDistance> {
        self.owner_min_distance()
    }

    pub fn remove_exact_synapse_from_object(&self) {
        if let Some(next) = self.next.get() {
            next.previous.set(self.previous.get());
        }
        if let Some(previous) = self.previous.get() {
            previous.next.set(self.next.get());
        } else {
            self.linked_object().exact_synapses.set(self.get_next());
        }
    }

    pub fn insert_exact_synapse_in_object(&self) {
        self.next.set(self.linked_object().exact_synapses.get());
        if let Some(next) = self.next.get() {
            next.previous.set(Some(self.rc()));
        }
        self.previous.set(None);
        self.linked_object().exact_synapses.set(Some(self.rc()));
    }

    pub fn remove_invalid_synapse_from_object(&self) {
        if let Some(next) = self.next.get() {
            next.previous.set(self.previous.get());
        }
        if let Some(previous) = self.previous.get() {
            previous.next.set(self.next.get());
        } else {
            self.linked_object().invalid_synapses.set(self.get_next());
        }
    }

    pub fn insert_invalid_synapse_in_object(&self) {
        self.next.set(self.linked_object().invalid_synapses.get());
        if let Some(next) = self.next.get() {
            next.previous.set(Some(self.rc()));
        }
        self.previous.set(None);
        self.linked_object().invalid_synapses.set(Some(self.rc()));
    }

    pub fn insert_in_hull_manager(&self, relative_hull_time: f32) -> f32 {
        let time = self.linked_object().environment.get().current_time.get();
        self.linked_object().to_real().hull_manager.insert_synapse(
            self.rc(),
            time,
            relative_hull_time,
        )
    }

    pub fn insert_lazy_in_hull_manager(&self, relative_hull_time: f32) -> f32 {
        self.linked_object()
            .to_real()
            .hull_manager
            .insert_lazy_synapse(self.rc(), relative_hull_time)
    }
}

impl HullListener for RealSynapse {
    fn min_list_index(&self) -> u32 {
        self.min_list_index.get()
    }

    fn set_min_list_index(&self, index: u32) {
        self.min_list_index.set(index);
    }

    fn get_hull_element_type(&self) -> HullElementType {
        HullElementType::Polygon
    }

    fn hull_limit_exceeded_event(&self, hull_intrusion_value: f32) {
        let min_distance = self.owner_min_distance();
        min_distance.min_distance_hull_limit_exceeded_event(hull_intrusion_value);
    }

    fn hull_manager_is_going_to_be_deleted_event(&self) {
        self.owner_min_distance().delete();
    }

    fn hull_manager_is_reset(&self, value_shift: f32, center_value_shift: f32) {
        let min_distance = self.owner_min_distance();
        min_distance.hull_manager_is_reset(value_shift, center_value_shift);
    }
}
