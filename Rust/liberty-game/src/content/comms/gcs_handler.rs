use crate::server::ControllerMessage;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct GcsHandlerBase;

impl GcsHandlerBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait GcsHandler: Any {
    fn gcs_handler_base(&self) -> &GcsHandlerBase;
    fn gcs_handler_rc(&self) -> Rc<dyn GcsHandler>;
    fn handle(&self, message: &Rc<dyn ControllerMessage>);
}
