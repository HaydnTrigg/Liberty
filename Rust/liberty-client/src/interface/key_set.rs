use crate::interface::KeyCommand;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct KeySet {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub commands: RefCell<Vec<Rc<KeyCommand>>>,
}

impl KeySet {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new("".to_string()),
            commands: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
