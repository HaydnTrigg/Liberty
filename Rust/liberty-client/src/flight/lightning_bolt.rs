use crate::common::Shape;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LightningBolt {
    pub this: Weak<Self>,
    pub start: Vector,
    pub end: Vector,
    pub shape: Option<Rc<Shape>>,
}

impl LightningBolt {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            start: Default::default(),
            end: Default::default(),
            shape: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
