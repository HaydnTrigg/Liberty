use crate::server::ControllerMessage;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct ContentObjectBase;

impl ContentObjectBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait ContentObject: Any {
    fn content_object_base(&self) -> &ContentObjectBase;
    fn content_object_rc(&self) -> Rc<dyn ContentObject>;
    fn handle_message(&self, message: &Rc<dyn ControllerMessage>);
    fn destruct(&self) {
        content_object_destruct(self)
    }
}

pub fn content_object_destruct<This: ContentObject + ?Sized>(_this: &This) {}

pub fn content_object_delete<This: ContentObject + ?Sized>(this: &This) {
    this.destruct()
}
