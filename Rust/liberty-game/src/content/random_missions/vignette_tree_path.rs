use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VignetteTreePath {
    pub this: Weak<Self>,
    pub base: RefCell<Vec<bool>>,
}

impl VignetteTreePath {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<VignetteTreePath>) {
        let values = other.base.borrow().clone();
        let mut base = self.base.borrow_mut();
        base.clear();
        base.extend(values);
    }
}
