use std::rc::Rc;

use crate::collisions::*;
use crate::simulation::*;

pub struct FrictionManager;

impl FrictionManager {
    pub fn get_associated_contact_point(min_distance: &MinDistance) -> Option<Rc<ContactPoint>> {
        let mut synapse: Option<Rc<FrictionSynapse>>;
        let first_object = min_distance.get_synapse(0).linked_object();
        let second_object = min_distance.get_synapse(1).linked_object();
        synapse = first_object.friction_synapses.get();
        while let Some(current_synapse) = synapse {
            let contact_point = current_synapse.contact_point.get();
            if (Rc::ptr_eq(&contact_point.get_synapse(0).owner_object, &second_object)
                || Rc::ptr_eq(&contact_point.get_synapse(1).owner_object, &second_object))
                && contact_point.is_same_as(min_distance)
            {
                return Some(contact_point);
            }
            synapse = current_synapse.next.get();
        }
        None
    }

    pub fn generate_contact_point(
        min_distance: &MinDistance,
        was_generated: &mut bool,
    ) -> Option<Rc<ContactPoint>> {
        if min_distance.status.get() != MinDistanceStatus::Exact {
            *was_generated = false;
            return None;
        }

        let existing_contact_point = Self::get_associated_contact_point(min_distance);
        if existing_contact_point.is_some() {
            *was_generated = false;
            return existing_contact_point;
        }

        let contact_point = ContactPoint::new(min_distance);

        *was_generated = true;
        Some(contact_point)
    }
}
