use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BigImageRectangle {
    pub this: Weak<Self>,
    pub left: Cell<f32>,
    pub bottom: Cell<f32>,
    pub right: Cell<f32>,
    pub top: Cell<f32>,
}

impl BigImageRectangle {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            left: Cell::new(Default::default()),
            bottom: Cell::new(Default::default()),
            right: Cell::new(Default::default()),
            top: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
