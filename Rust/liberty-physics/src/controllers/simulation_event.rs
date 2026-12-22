use std::rc::Rc;

use crate::simulation::{PhysicsEnvironment, SimulationUnit};
use crate::utility::{NumericLimits, OptLink};

pub struct SimulationEvent {
    pub delta_time: f32,
    pub inverse_delta_time: f32,
    pub environment: Rc<PhysicsEnvironment>,
    simulated_unit: OptLink<SimulationUnit>,
}

impl SimulationEvent {
    pub fn new(environment: &Rc<PhysicsEnvironment>, delta_time: f32) -> SimulationEvent {
        let (delta_time, inverse_delta_time) = if delta_time > NumericLimits::FLOAT_EPSILON {
            (delta_time, 1.0f32 / delta_time)
        } else {
            (
                environment.delta_psi_time(),
                environment.inverse_delta_psi_time(),
            )
        };
        SimulationEvent {
            delta_time,
            inverse_delta_time,
            environment: environment.clone(),
            simulated_unit: OptLink::none(),
        }
    }

    pub fn new_psi(environment: &Rc<PhysicsEnvironment>) -> SimulationEvent {
        SimulationEvent {
            delta_time: environment.delta_psi_time(),
            inverse_delta_time: environment.inverse_delta_psi_time(),
            environment: environment.clone(),
            simulated_unit: OptLink::none(),
        }
    }

    pub fn simulated_unit(&self) -> Rc<SimulationUnit> {
        self.simulated_unit
            .require("No simulation unit is running its controllers.")
    }

    pub fn set_simulated_unit(&self, value: Rc<SimulationUnit>) {
        self.simulated_unit.set(Some(value));
    }
}
