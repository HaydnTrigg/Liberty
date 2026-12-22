use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SpeedLimit {
    pub this: Weak<Self>,
    pub speed: Cell<f32>,
    pub throttle: Cell<f32>,
    pub turn_speed: Cell<f32>,
    pub followers_in_place: Cell<bool>,
}

impl SpeedLimit {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            speed: Cell::new(Default::default()),
            throttle: Cell::new(Default::default()),
            turn_speed: Cell::new(Default::default()),
            followers_in_place: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
