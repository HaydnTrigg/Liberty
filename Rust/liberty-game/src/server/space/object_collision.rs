use crate::server::space::ServerObject;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ObjectCollision {
    pub this: Weak<Self>,
    pub other: Rc<dyn ServerObject>,
    pub other_sub_object: Cell<u16>,
}

impl ObjectCollision {
    pub fn new() -> Rc<Self> {
        panic!("An object collision needs the other object.")
    }
    pub fn new_other(other: Rc<dyn ServerObject>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            other,
            other_sub_object: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
