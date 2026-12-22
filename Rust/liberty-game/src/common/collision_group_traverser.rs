use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CollisionGroupTraverser {
    pub this: Weak<Self>,
    pub restart_pending: Cell<bool>,
    pub current: Cell<u16>,
}

impl CollisionGroupTraverser {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            restart_pending: Cell::new(true),
            current: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn restart(&self) {
        self.restart_pending.set(true);
    }
}
