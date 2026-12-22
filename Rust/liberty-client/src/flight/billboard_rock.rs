use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BillboardRock {
    pub this: Weak<Self>,
    pub position: Cell<Vector>,
    pub size: Cell<f32>,
    pub alpha: Cell<f32>,
    pub shown: Cell<bool>,
    pub flips: RefCell<Vec<bool>>,
    pub index_fraction: Cell<f32>,
}

impl BillboardRock {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            flips: RefCell::new(vec![false; 4]),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
