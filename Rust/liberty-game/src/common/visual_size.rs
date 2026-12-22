use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VisualSize {
    pub this: Weak<Self>,
    pub width: Cell<i32>,
    pub height: Cell<i32>,
    pub ascent: Cell<i32>,
    pub descent: Cell<i32>,
}

impl VisualSize {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            width: Cell::new(0),
            height: Cell::new(0),
            ascent: Cell::new(0),
            descent: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
