use std::rc::Rc;

use crate::collisions::{MinDistance, Synapse};
use crate::utility::ISerialNumbered;

pub type MinDistanceBase = MinDistance;

impl MinDistance {
    pub fn collision_distance_selector(&self) -> u32 {
        self.collision_distance_selector_bits.get()
    }

    pub fn set_collision_distance_selector(&self, value: u32) {
        self.collision_distance_selector_bits.set(value & 0xff);
    }

    pub fn get_min_distance_synapse(&self, synapse_index: i32) -> Rc<Synapse> {
        self.synapses[synapse_index as usize].clone()
    }
}

impl ISerialNumbered for MinDistance {
    fn serial_number(&self) -> i32 {
        self.serial_number.get()
    }
}
