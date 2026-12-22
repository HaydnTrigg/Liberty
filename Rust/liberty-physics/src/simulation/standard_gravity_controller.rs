use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;

pub struct StandardGravityController {
    this: Weak<StandardGravityController>,
    pub gravity: Cell<FloatPoint>,
}

impl StandardGravityController {
    pub fn new() -> Rc<StandardGravityController> {
        Rc::new_cyclic(|this| StandardGravityController {
            this: this.clone(),
            gravity: Cell::new(FloatPoint::default()),
        })
    }

    pub fn rc(&self) -> Rc<StandardGravityController> {
        self.this.upgrade().unwrap()
    }

    pub fn set_standard_gravity(&self, gravity: &mut FloatPoint) {
        let mut standard_gravity = self.gravity.get();
        standard_gravity.set(gravity);
        self.gravity.set(standard_gravity);
    }
}

impl IController for StandardGravityController {
    fn core_is_going_to_be_deleted_event(&self, _core: &Rc<Core>) {}

    fn get_associated_controlled_cores(&self) -> Rc<RefCell<Vec<Rc<Core>>>> {
        independent_controller_empty_list()
    }

    fn do_simulation_controller(
        &self,
        simulation_event: &SimulationEvent,
        core_list: &Rc<RefCell<Vec<Rc<Core>>>>,
    ) {
        let mut core_index: i32;
        core_index = core_list.borrow().len() as i32 - 1;
        while core_index >= 0 {
            let core = core_list.borrow()[core_index as usize].clone();

            core.global_damp_core(simulation_event.delta_time);
            core.commit_all_async_pushes();
            let mut speed = core.speed.get();
            speed.add_multiple_in_place(&self.gravity.get(), simulation_event.delta_time);
            core.speed.set(speed);
            core_index -= 1;
        }
    }

    fn get_controller_priority(&self) -> ControllerPriority {
        ControllerPriority::Gravity
    }
}

impl IIndependentController for StandardGravityController {}
