use crate::common::BaseId;
use glam::Vec3;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BasePosition {
    pub this: Weak<Self>,
    pub base_2: Cell<BaseId>,
    pub position: Cell<Vec3>,
}

impl BasePosition {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base_2: Cell::new(BaseId::none()),
            position: Cell::new(Vec3::new(0.0, 0.0, 0.0)),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
