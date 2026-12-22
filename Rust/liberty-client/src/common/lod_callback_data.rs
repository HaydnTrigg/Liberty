use crate::common::LodRanges;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LodCallbackData {
    pub this: Weak<Self>,
    pub lods: RefCell<Option<Rc<LodRanges>>>,
    pub max_range: Cell<f32>,
    pub first_level: Cell<i32>,
    pub scale: Cell<f32>,
}

impl LodCallbackData {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            lods: RefCell::new(Default::default()),
            max_range: Cell::new(Default::default()),
            first_level: Cell::new(Default::default()),
            scale: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
