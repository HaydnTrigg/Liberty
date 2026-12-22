use crate::common::WatchableState;
use std::any::Any;
use std::rc::Rc;

pub trait IWatchable: Any {
    fn watchable_state(&self) -> Rc<WatchableState>;
}

impl dyn IWatchable {
    pub fn destruct(this_value: &Rc<dyn IWatchable>) {
        this_value.watchable_state().raise_gone();
    }
}
