use std::cell::RefCell;
use std::rc::Rc;

use crate::controllers::*;
use crate::simulation::*;

#[derive(Clone)]
pub struct SimulationUnitControllerCoreList {
    pub controller: Rc<dyn IController>,
    pub cores_controlled_by: Rc<RefCell<Vec<Rc<Core>>>>,
}

impl SimulationUnitControllerCoreList {
    pub fn new(controller: &Rc<dyn IController>) -> SimulationUnitControllerCoreList {
        SimulationUnitControllerCoreList {
            controller: controller.clone(),
            cores_controlled_by: Rc::new(RefCell::new(Vec::with_capacity(2))),
        }
    }
}
