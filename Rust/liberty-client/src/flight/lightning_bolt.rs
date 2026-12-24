use crate::common::Shape;
use glam::Vec3;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LightningBolt {
    pub this: Weak<Self>,
    pub start: Vec3,
    pub end: Vec3,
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
