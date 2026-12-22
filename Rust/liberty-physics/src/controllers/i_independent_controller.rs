use std::cell::RefCell;
use std::rc::Rc;

use crate::controllers::IController;
use crate::simulation::Core;

pub trait IIndependentController: IController {}

thread_local! {
    static EMPTY_LIST: Rc<RefCell<Vec<Rc<Core>>>> = Rc::new(RefCell::new(Vec::new()));
}

pub fn independent_controller_empty_list() -> Rc<RefCell<Vec<Rc<Core>>>> {
    EMPTY_LIST.with(Rc::clone)
}
