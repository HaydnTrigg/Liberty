use crate::content::SystemPathLabel;
use std::rc::Rc;

#[derive(Clone, Copy, Default)]
pub struct SystemPathLabelLess;

impl SystemPathLabelLess {
    pub fn invoke(&self, first: &Rc<SystemPathLabel>, second: &Rc<SystemPathLabel>) -> bool {
        first.label.get().id < second.label.get().id
    }
}
