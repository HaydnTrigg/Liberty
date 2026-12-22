use crate::common::PhysicsSystemCreateParameters;
use crate::server::space::ServerObject;
use std::rc::Rc;
use std::rc::Weak;

pub struct HomelessObject {
    pub this: Weak<Self>,
    pub parameters: Rc<PhysicsSystemCreateParameters>,
    pub object: Rc<dyn ServerObject>,
}

impl HomelessObject {
    pub fn new() -> Rc<Self> {
        panic!("A homeless object needs its object.")
    }
    pub fn new_object(object: Rc<dyn ServerObject>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            parameters: PhysicsSystemCreateParameters::new(),
            object,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
