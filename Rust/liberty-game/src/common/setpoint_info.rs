use crate::common::Csys;
use crate::common::SetpointProperties;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SetpointInfo {
    pub this: Weak<Self>,
    pub name: RefCell<Option<String>>,
    pub csys: Rc<Csys>,
    pub properties: Rc<SetpointProperties>,
}

impl SetpointInfo {
    pub fn new() -> Rc<Self> {
        let info = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new(None),
            csys: Csys::new(),
            properties: SetpointProperties::new(),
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
        self.destruct();
    }
    pub fn clear(&self) {
        *self.name.borrow_mut() = None;
        self.csys.set_identity();
        self.properties.clear();
    }
    pub fn destroy(&self) {
        *self.name.borrow_mut() = None;
        self.clear();
    }
}
