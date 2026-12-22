use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct ImageBaseBase;

impl ImageBaseBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait ImageBase: Any {
    fn image_base_base(&self) -> &ImageBaseBase;
    fn image_base_rc(&self) -> Rc<dyn ImageBase>;
    fn delete(&self) {
        image_base_delete(self)
    }
    fn load(&self, file: &str) -> bool;
    fn draw(&self);
}

pub fn image_base_delete<This: ImageBase + ?Sized>(_this: &This) {}
