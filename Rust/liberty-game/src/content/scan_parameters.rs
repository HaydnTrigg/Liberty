use crate::content::ScanCargo;
use crate::content::VectorSet;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ScanParameters {
    pub this: Weak<Self>,
    pub cargo: Rc<VectorSet<Rc<ScanCargo>>>,
    pub chance: Cell<f32>,
    pub announce: Cell<bool>,
}

impl ScanParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            cargo: VectorSet::new(),
            chance: Cell::new(1.0),
            announce: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
