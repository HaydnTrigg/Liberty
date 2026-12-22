use std::rc::Rc;

use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;

pub struct ControllerManager;

impl ControllerManager {
    pub fn remove_controller_from_environment(controller: &Rc<dyn IController>, silently: bool) {
        let controlled_cores = controller.get_associated_controlled_cores();

        let mut reference_unit: Option<Rc<SimulationUnit>> = None;
        let mut core_index: i32;
        core_index = controlled_cores.borrow().len() as i32 - 1;
        while core_index >= 0 {
            let core = controlled_cores.borrow()[core_index as usize].clone();
            core.remove_core_controller(controller);
            reference_unit = Some(core.simulation_unit_of_core.get());
            core_index -= 1;
        }
        if let Some(reference_unit) = reference_unit {
            reference_unit.union_find_needed.set(true);
            if !silently {
                reference_unit.ensure_in_simulation();
            }
        }
    }

    pub fn ensure_controller_in_simulation(controller: &Rc<dyn IController>) {
        let controlled_cores = controller.get_associated_controlled_cores();
        if !controlled_cores.borrow().is_empty() {
            let first_core = controlled_cores.borrow()[0].clone();
            first_core
                .simulation_unit_of_core
                .get()
                .ensure_in_simulation();
        }
    }

    pub fn announce_controller_to_environment(
        environment: &Rc<PhysicsEnvironment>,
        controller: &Rc<dyn IController>,
    ) {
        let controlled_cores = controller.get_associated_controlled_cores();

        let mut reference_unit: Option<Rc<SimulationUnit>> = None;
        let mut did_fusion = false;
        let mut any_core_awake = false;

        let mut core_index: i32;
        core_index = controlled_cores.borrow().len() as i32 - 1;
        while core_index >= 0 {
            let controlled_core = controlled_cores.borrow()[core_index as usize].clone();
            if !controlled_core.physically_unmovable.get() {
                any_core_awake |= !matches!(
                    controlled_core.movement_state.get(),
                    MovementType::NotSimulated | MovementType::StaticPhantom
                );
                let core_unit = controlled_core.simulation_unit_of_core.get();
                if let Some(reference_unit) = &reference_unit {
                    if !same(&core_unit, reference_unit) {
                        reference_unit.absorb_cores(&core_unit);
                        core_unit.delete();
                        did_fusion = true;
                    }
                } else {
                    reference_unit = Some(core_unit);
                }

                controlled_core.add_core_controller(controller);
            }
            core_index -= 1;
        }

        if did_fusion {
            debug_assert!(reference_unit.is_some());
            let reference_unit = reference_unit.as_ref().unwrap();
            reference_unit.clear_redundants();
            reference_unit.calculate_redundants();
        }

        if any_core_awake {
            debug_assert!(reference_unit.is_some());
            reference_unit.unwrap().revive_for_simulation(environment);
        }
    }
}
