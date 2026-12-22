use std::rc::{Rc, Weak};

use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;

pub struct SimulationUnitsManager {
    this: Weak<SimulationUnitsManager>,
    pub unit_slots: Vec<OptLink<SimulationUnit>>,
    pub still_slot: OptLink<SimulationUnit>,
}

impl SimulationUnitsManager {
    pub const SLOT_COUNT: i32 = 100;

    pub fn new() -> Rc<SimulationUnitsManager> {
        Rc::new_cyclic(|this| SimulationUnitsManager {
            this: this.clone(),
            unit_slots: (0..Self::SLOT_COUNT).map(|_| OptLink::none()).collect(),
            still_slot: OptLink::none(),
        })
    }

    pub fn rc(&self) -> Rc<SimulationUnitsManager> {
        self.this.upgrade().unwrap()
    }

    pub fn add_unit_to_slot(
        &self,
        simulation_unit: &Rc<SimulationUnit>,
        slot: &OptLink<SimulationUnit>,
    ) {
        let first_unit = slot.get();
        simulation_unit.next_unit.set(first_unit.clone());
        if let Some(first_unit) = first_unit {
            first_unit.previous_unit.set(Some(simulation_unit.clone()));
        }
        simulation_unit.previous_unit.set(None);
        slot.set(Some(simulation_unit.clone()));
    }

    pub fn add_unit_to_manager(&self, simulation_unit: &Rc<SimulationUnit>) {
        let slot = if simulation_unit.movement_type.get() < MovementType::NotSimulated {
            &self.unit_slots[0]
        } else {
            &self.still_slot
        };
        self.add_unit_to_slot(simulation_unit, slot);
    }

    pub fn remove_unit_from_slot(
        &self,
        simulation_unit: &SimulationUnit,
        slot: &OptLink<SimulationUnit>,
    ) {
        let previous_unit: Option<Rc<SimulationUnit>> = simulation_unit.previous_unit.get();
        let next_unit: Option<Rc<SimulationUnit>> = simulation_unit.next_unit.get();

        if let Some(previous_unit) = &previous_unit {
            previous_unit.next_unit.set(next_unit.clone());
        } else {
            slot.set(next_unit.clone());
        }
        if let Some(next_unit) = &next_unit {
            next_unit.previous_unit.set(previous_unit);
        }
    }

    pub fn remove_unit_from_manager(&self, simulation_unit: &SimulationUnit) {
        let slot = if simulation_unit.movement_type.get() < MovementType::NotSimulated {
            &self.unit_slots[0]
        } else {
            &self.still_slot
        };
        self.remove_unit_from_slot(simulation_unit, slot);
    }

    pub fn simulate_units_psi(
        &self,
        environment: &Rc<PhysicsEnvironment>,
        touched_cores: &mut Vec<Rc<Core>>,
    ) {
        let manager = self;
        let simulation_event = SimulationEvent::new_psi(environment);

        let unit = manager.unit_slots[0].get();
        if let Some(mut unit) = unit {
            let next_unit = unit.next_unit.get();
            if let Some(mut next_unit) = next_unit {
                let second_next_unit = next_unit.next_unit.get();
                if let Some(mut second_next_unit) = second_next_unit {
                    let mut third_next_unit = second_next_unit.next_unit.get();

                    while let Some(current_third_next_unit) = third_next_unit {
                        unit.simulate_psi(&simulation_event, touched_cores);

                        unit = next_unit;
                        next_unit = second_next_unit;
                        second_next_unit = current_third_next_unit.clone();
                        third_next_unit = current_third_next_unit.next_unit.get();
                    }
                    second_next_unit.simulate_psi(&simulation_event, touched_cores);
                }
                next_unit.simulate_psi(&simulation_event, touched_cores);
            }
            unit.simulate_psi(&simulation_event, touched_cores);
        }
    }
}
