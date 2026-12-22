use crate::common::QuadRect;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Quad {
    pub this: Weak<Self>,
    pub rect: Cell<QuadRect>,
    pub z: Cell<f32>,
    pub rhw: Cell<f32>,
    pub uv: Cell<QuadRect>,
    pub color: Cell<u32>,
}

impl Quad {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            rect: Cell::new(Default::default()),
            z: Cell::new(Default::default()),
            rhw: Cell::new(Default::default()),
            uv: Cell::new(Default::default()),
            color: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
