use crate::common::ReputationGroupId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EmpathyRate {
    pub this: Weak<Self>,
    pub group: Cell<ReputationGroupId>,
    pub rate: Cell<f32>,
}

impl EmpathyRate {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            group: Cell::new(Default::default()),
            rate: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn has_lower_rate_than(&self, other: &Rc<EmpathyRate>) -> bool {
        self.rate.get() < other.rate.get()
    }
}
