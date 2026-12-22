use crate::common::FontString;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StringReference {
    pub this: Weak<Self>,
    pub value: RefCell<Option<Rc<dyn FontString>>>,
}

impl StringReference {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            value: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        let value = self.value.borrow_mut().take();
        if let Some(value) = value {
            value.release();
        }
    }
}
