use std::rc::Rc;

use crate::collisions::{CompactEdge, CompactLedge, MinDistance, RealSynapse};
use crate::simulation::RealObject;

pub type Synapse = RealSynapse;

impl RealSynapse {
    pub fn linked_object(&self) -> Rc<RealObject> {
        self.linked_object.require("The synapse is not linked.")
    }

    pub fn edge(&self) -> Rc<CompactEdge> {
        self.edge.require("The synapse has no edge.")
    }

    pub fn set_edge(&self, value: Rc<CompactEdge>) {
        self.edge.set(Some(value));
    }

    pub fn owner_min_distance(&self) -> Rc<MinDistance> {
        self.owner_min_distance.get()
    }

    pub fn initialize_synapse_real(&self, object_to_link: &Rc<RealObject>) {
        self.linked_object.set(Some(object_to_link.clone()));
    }

    pub fn ledge(&self) -> Rc<CompactLedge> {
        self.edge().compact_ledge()
    }
}
