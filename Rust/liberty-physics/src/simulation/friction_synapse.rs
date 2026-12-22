use std::rc::{Rc, Weak};

use crate::collisions::*;
use crate::simulation::*;
use crate::utility::*;

pub struct FrictionSynapse {
    this: Weak<FrictionSynapse>,
    pub next: OptLink<FrictionSynapse>,
    pub previous: OptWeakLink<FrictionSynapse>,
    pub owner_object: Rc<RealObject>,
    pub contact_point: WeakLink<ContactPoint>,
    pub status: SynapsePolygonStatus,
    pub edge: Rc<CompactEdge>,
}

impl FrictionSynapse {
    pub fn new(
        contact_point: &Rc<ContactPoint>,
        real_object: &Rc<RealObject>,
        edge: &Rc<CompactEdge>,
        status: SynapsePolygonStatus,
    ) -> Rc<FrictionSynapse> {
        let synapse = Rc::new_cyclic(|this| FrictionSynapse {
            this: this.clone(),
            next: OptLink::none(),
            previous: OptWeakLink::none(),
            owner_object: real_object.clone(),
            contact_point: WeakLink::new(contact_point),
            status,
            edge: edge.clone(),
        });
        synapse.next.set(real_object.friction_synapses.get());
        synapse.previous.set(None);
        if let Some(next) = synapse.next.get() {
            next.previous.set(Some(synapse.clone()));
        }
        real_object.friction_synapses.set(Some(synapse.clone()));
        synapse
    }

    pub fn rc(&self) -> Rc<FrictionSynapse> {
        self.this.upgrade().unwrap()
    }

    pub fn remove_from_object(&self) {
        if let Some(next) = self.next.get() {
            next.previous.set(self.previous.get());
        }
        if let Some(previous) = self.previous.get() {
            previous.next.set(self.next.get());
        } else {
            self.owner_object.friction_synapses.set(self.next.get());
        }
    }

    pub fn material_index(&self) -> i32 {
        self.edge.triangle().material_index()
    }

    pub fn is_same_as(&self, other_synapse: &RealSynapse) -> bool {
        let this_synapse = self;

        let synapse_status = this_synapse.status;
        if synapse_status != other_synapse.status.get() {
            return false;
        }

        match synapse_status {
            SynapsePolygonStatus::Point => {
                let this_ledge = this_synapse.edge.compact_ledge();
                let other_ledge = other_synapse.edge().compact_ledge();
                if !Rc::ptr_eq(&this_ledge, &other_ledge) {
                    return false;
                }

                if this_synapse.edge.start_point_index() != other_synapse.edge().start_point_index()
                {
                    return false;
                }
                true
            }
            SynapsePolygonStatus::Triangle => Rc::ptr_eq(
                &this_synapse.edge.triangle(),
                &other_synapse.edge().triangle(),
            ),
            SynapsePolygonStatus::Ball => true,
            SynapsePolygonStatus::Edge => {
                Rc::ptr_eq(&this_synapse.edge, &other_synapse.edge())
                    || Rc::ptr_eq(&this_synapse.edge.opposite(), &other_synapse.edge())
            }
            _ => unreachable!(),
        }
    }
}
