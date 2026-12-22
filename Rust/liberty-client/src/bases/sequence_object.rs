use crate::bases::SupportObject;
use std::rc::Rc;
use std::rc::Weak;

pub struct SequenceObject {
    pub this: Weak<Self>,
    pub object: Rc<dyn SupportObject>,
    pub name: String,
}

impl SequenceObject {
    pub fn new(object: Rc<dyn SupportObject>, name: String) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object,
            name,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
