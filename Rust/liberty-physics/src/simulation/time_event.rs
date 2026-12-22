use std::rc::Rc;

use crate::simulation::*;

pub trait TimeEvent {
    fn min_list_index(&self) -> i32;
    fn set_min_list_index(&self, index: i32);
    fn simulate_time_event(&self, environment: &Rc<PhysicsEnvironment>);
}
