use crate::common::EngineLight;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EngineLightList {
    pub this: Weak<Self>,
    pub first: RefCell<Option<Rc<dyn EngineLight>>>,
    pub last: RefCell<Option<Rc<dyn EngineLight>>>,
}

impl EngineLightList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            first: RefCell::new(Default::default()),
            last: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
