use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct FieldPiece {
    pub this: Weak<Self>,
    pub start: Cell<i32>,
    pub end: Cell<i32>,
    pub position: Cell<Vector>,
    pub radius: Cell<f32>,
}

impl FieldPiece {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            start: Cell::new(Default::default()),
            end: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            radius: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
