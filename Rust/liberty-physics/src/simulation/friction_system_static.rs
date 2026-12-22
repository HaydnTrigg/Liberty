use std::cell::RefCell;
use std::rc::{Rc, Weak};

use crate::collisions::*;
use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;

pub struct FrictionSystemStatic {
    this: Weak<FrictionSystemStatic>,
    pub owner_system: WeakLink<FrictionSystem>,
}

impl FrictionSystemStatic {
    pub fn new(owner_system: &Rc<FrictionSystem>) -> Rc<FrictionSystemStatic> {
        Rc::new_cyclic(|this| FrictionSystemStatic {
            this: this.clone(),
            owner_system: WeakLink::new(owner_system),
        })
    }

    pub fn rc(&self) -> Rc<FrictionSystemStatic> {
        self.this.upgrade().unwrap()
    }

    fn do_simulation_single_friction(&self, simulation_event: &SimulationEvent) {
        let owner_system = self.owner_system.get();
        let contact_point = owner_system.first_contact_point.get();
        debug_assert!(contact_point.is_some());
        let contact_point = contact_point.unwrap();

        contact_point.static_friction_single(
            simulation_event,
            MinDistanceSettings::instance().friction_distance.get(),
            1.0,
        );

        if (contact_point.last_gap_length.get()
            >= MinDistanceSettings::instance()
                .max_distance_for_friction
                .get())
            || contact_point.contact_info().friction_is_broken.get()
        {
            owner_system.delete_contact_point(&contact_point);
        }
    }
}

impl IController for FrictionSystemStatic {
    fn core_is_going_to_be_deleted_event(&self, deleted_core: &Rc<Core>) {
        let owner_system = self.owner_system.get();
        let mut pair_index = owner_system.core_pairs.borrow().len() as i32 - 1;
        while pair_index >= 0 {
            let pair = owner_system.core_pairs.borrow()[pair_index as usize].clone();
            if pair.cores[0].is(deleted_core) || pair.cores[1].is(deleted_core) {
                let mut contact_index = pair.contact_points.borrow().len() as i32 - 1;
                while contact_index >= 0 {
                    let contact_point =
                        pair.contact_points.borrow()[contact_index as usize].clone();
                    owner_system.delete_contact_point(&contact_point);
                    contact_index -= 1;
                }
            }
            pair_index -= 1;
        }

        let friction_system = owner_system;
        if friction_system.contact_point_count.get() == 0 {
            friction_system.delete();
        }
    }

    fn get_associated_controlled_cores(&self) -> Rc<RefCell<Vec<Rc<Core>>>> {
        independent_controller_empty_list()
    }

    fn do_simulation_controller(
        &self,
        simulation_event: &SimulationEvent,
        _core_list: &Rc<RefCell<Vec<Rc<Core>>>>,
    ) {
        let owner_system = self.owner_system.get();
        if owner_system.contact_point_count.get() <= 1 {
            self.do_simulation_single_friction(simulation_event);
        } else {
            owner_system.do_friction_system(simulation_event);
        }

        if owner_system.contact_point_count.get() == 0 {
            owner_system.delete();
            simulation_event
                .simulated_unit()
                .union_find_needed
                .set(true);
            return;
        }
        if owner_system.union_find_necessary.get() {
            owner_system.union_find_necessary.set(false);
            let split_father = owner_system.union_find_friction_system();
            if let Some(split_father) = split_father {
                owner_system.split_friction_system(&split_father);
                split_father
                    .simulation_unit_of_core
                    .get()
                    .union_find_needed
                    .set(true);
            }
        }
    }

    fn get_controller_priority(&self) -> ControllerPriority {
        ControllerPriority::StaticFriction
    }
}

impl IIndependentController for FrictionSystemStatic {}
