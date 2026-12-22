use crate::interface::KeyModifiers;
use liberty_platform::VirtualKey;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct KeyBinding {
    pub this: Weak<Self>,
    pub key: Cell<VirtualKey>,
    pub modifiers: Cell<KeyModifiers>,
}

impl KeyBinding {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            key: Cell::new(Default::default()),
            modifiers: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
