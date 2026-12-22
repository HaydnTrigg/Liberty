use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct ControllerMessageBase;

impl ControllerMessageBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait ControllerMessage: Any {
    fn controller_message_base(&self) -> &ControllerMessageBase;
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage>;
}
