use crate::common::AmbientScriptType;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct AmbientScriptInfo {
    pub this: Weak<Self>,
    pub r#type: Cell<AmbientScriptType>,
    pub name: RefCell<Option<String>>,
    pub priority: Cell<u32>,
}

impl AmbientScriptInfo {
    pub fn new() -> Rc<Self> {
        let info = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            r#type: Cell::new(AmbientScriptType::default()),
            name: RefCell::new(None),
            priority: Cell::new(0),
        });
        info.clear();
        info
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.destroy();
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn clear(&self) {
        self.r#type.set(AmbientScriptType::None);
        *self.name.borrow_mut() = None;
        self.priority.set(0);
    }
    pub fn destroy(&self) {
        *self.name.borrow_mut() = None;
    }
}
