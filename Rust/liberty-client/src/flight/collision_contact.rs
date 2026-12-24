use glam::Vec3;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CollisionContact {
    pub this: Weak<Self>,
    pub position: Cell<Vec3>,
    pub normal: Cell<Vec3>,
    pub impulse: Cell<Vec3>,
}

impl CollisionContact {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: Cell::new(Default::default()),
            normal: Cell::new(Default::default()),
            impulse: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
