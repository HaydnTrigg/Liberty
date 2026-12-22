use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct FormationPosition {
    pub this: Weak<Self>,
    pub position: Vector,
    pub orientation: Matrix3,
    pub player: bool,
}

impl FormationPosition {
    pub fn new(position: Vector, orientation: Matrix3, player: bool) -> Rc<Self> {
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
