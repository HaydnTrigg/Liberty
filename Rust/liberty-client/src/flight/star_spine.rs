use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StarSpine {
    pub this: Weak<Self>,
    pub x: Cell<f32>,
    pub y: Cell<f32>,
    pub length: Cell<f32>,
    pub width: Cell<f32>,
    pub inner_color: Cell<Vector>,
    pub outer_color: Cell<Vector>,
    pub alpha: Cell<f32>,
}

impl StarSpine {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            x: Cell::new(Default::default()),
            y: Cell::new(Default::default()),
            length: Cell::new(Default::default()),
            width: Cell::new(Default::default()),
            inner_color: Cell::new(Default::default()),
            outer_color: Cell::new(Default::default()),
            alpha: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
