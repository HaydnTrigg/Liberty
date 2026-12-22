use std::cell::RefCell;
use std::rc::Rc;

use crate::controllers::{ControllerPriority, SimulationEvent};
use crate::simulation::Core;

pub trait IController {
    fn core_is_going_to_be_deleted_event(&self, _core: &Rc<Core>) {}

    fn get_associated_controlled_cores(&self) -> Rc<RefCell<Vec<Rc<Core>>>>;

    fn do_simulation_controller(
        &self,
        simulation_event: &SimulationEvent,
        core_list: &Rc<RefCell<Vec<Rc<Core>>>>,
    );

    fn get_controller_priority(&self) -> ControllerPriority;
}
