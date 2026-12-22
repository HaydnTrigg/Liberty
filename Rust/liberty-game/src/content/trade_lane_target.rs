use crate::common::WeightedVector;
use crate::content::SystemZone;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TradeLaneTarget {
    pub this: Weak<Self>,
    pub ring_index: Cell<i32>,
    pub zones: Rc<WeightedVector<Rc<SystemZone>>>,
}

impl TradeLaneTarget {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ring_index: Cell::new(0),
            zones: WeightedVector::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
