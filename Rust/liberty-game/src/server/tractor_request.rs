use crate::common::ObjectId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TractorRequest {
    pub this: Weak<Self>,
    pub ship: Cell<ObjectId>,
    pub tractor: Cell<u16>,
    pub objects: RefCell<Vec<ObjectId>>,
}

impl TractorRequest {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship: Cell::new(Default::default()),
            tractor: Cell::new(Default::default()),
            objects: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
