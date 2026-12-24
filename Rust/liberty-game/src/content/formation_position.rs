use glam::{Mat3, Vec3};
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct FormationPosition {
    pub this: Weak<Self>,
    pub position: Vec3,
    pub orientation: Mat3,
    pub player: bool,
}

impl FormationPosition {
    pub fn new(position: Vec3, orientation: Mat3, player: bool) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position,
            orientation,
            player,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
