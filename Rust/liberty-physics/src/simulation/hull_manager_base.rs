use std::cell::{Cell, RefCell};

use crate::simulation::*;
use crate::utility::*;

pub type HullManagerBase = HullManager;

impl HullManager {
    pub fn new() -> HullManager {
        HullManager {
            last_update_time: Cell::new(PhysicsTime::new(0.0)),
            gradient: Cell::new(0.0),
            center_gradient: Cell::new(0.0),
            hull_value_at_last_update: Cell::new(0.0),
            hull_center_value_at_last_update: Cell::new(0.0),
            hull_value_next_psi: Cell::new(0.0),
            time_of_next_reset: Cell::new(0),
            sorted_synapses: RefCell::new(MinList::new(8)),
        }
    }
}

impl Default for HullManager {
    fn default() -> Self {
        Self::new()
    }
}
