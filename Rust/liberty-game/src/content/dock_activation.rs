use crate::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DockActivation {
    pub this: Weak<Self>,
    pub object: Cell<ObjectId>,
    pub dock_point_index: Cell<i32>,
    pub active: Cell<bool>,
}

impl DockActivation {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: Cell::new(Default::default()),
            dock_point_index: Cell::new(Default::default()),
            active: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<DockActivation> {
        let copy = DockActivation::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<DockActivation>) {
        self.object.set(other.object.get());
        self.dock_point_index.set(other.dock_point_index.get());
        self.active.set(other.active.get());
    }
}
