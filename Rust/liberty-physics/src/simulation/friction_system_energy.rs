use std::cell::RefCell;
use std::rc::{Rc, Weak};

use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;

pub struct FrictionSystemEnergy {
    this: Weak<FrictionSystemEnergy>,
    pub owner_system: WeakLink<FrictionSystem>,
}

impl FrictionSystemEnergy {
    pub fn new(owner_system: &Rc<FrictionSystem>) -> Rc<FrictionSystemEnergy> {
        Rc::new_cyclic(|this| FrictionSystemEnergy {
            this: this.clone(),
            owner_system: WeakLink::new(owner_system),
        })
    }

    pub fn rc(&self) -> Rc<FrictionSystemEnergy> {
        self.this.upgrade().unwrap()
    }
}

impl IController for FrictionSystemEnergy {
    fn core_is_going_to_be_deleted_event(&self, _core: &Rc<Core>) {}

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
            let contact_point = owner_system.first_contact_point.get();
            debug_assert!(contact_point.is_some());
            contact_point.unwrap().recalculate_friction_values();
            return;
        }

        owner_system.recalculate_all_contact_points();
        if simulation_event.simulated_unit().just_slowed_down.get() {
            owner_system.clear_integrated_anti_energy();
        }
        if !simulation_event.simulated_unit().has_fast_objects.get() {
            owner_system.remove_energy_gained_by_real_friction();
        }
    }

    fn get_controller_priority(&self) -> ControllerPriority {
        ControllerPriority::EnergyFriction
    }
}

impl IIndependentController for FrictionSystemEnergy {}
