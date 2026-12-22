use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StarFlareBead {
    pub this: Weak<Self>,
    pub position: Cell<f32>,
    pub size: Cell<f32>,
    pub r: Cell<f32>,
    pub g: Cell<f32>,
    pub b: Cell<f32>,
    pub a: Cell<f32>,
}

impl StarFlareBead {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: Cell::new(Default::default()),
            size: Cell::new(Default::default()),
            r: Cell::new(Default::default()),
            g: Cell::new(Default::default()),
            b: Cell::new(Default::default()),
            a: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
