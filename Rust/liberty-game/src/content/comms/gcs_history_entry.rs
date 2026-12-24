use glam::Vec3;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsHistoryEntry {
    pub this: Weak<Self>,
    pub time: Cell<f32>,
    pub position: Cell<Vec3>,
}

impl GcsHistoryEntry {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            time: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
