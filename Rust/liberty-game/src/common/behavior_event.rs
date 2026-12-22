use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct BehaviorEventBase;

impl BehaviorEventBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait BehaviorEvent: Any {
    fn behavior_event_base(&self) -> &BehaviorEventBase;
    fn behavior_event_rc(&self) -> Rc<dyn BehaviorEvent>;
}
