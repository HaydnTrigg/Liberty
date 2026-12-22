use crate::content::ControlledObjectComm;
use crate::content::NameLimits;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct DialogLine {
    pub this: Weak<Self>,
    pub speaker: RefCell<String>,
    pub listener: RefCell<String>,
    pub first: Cell<bool>,
    pub comm: Rc<ControlledObjectComm>,
}

impl DialogLine {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            speaker: RefCell::new(String::new()),
            listener: RefCell::new(String::new()),
            first: Cell::new(false),
            comm: ControlledObjectComm::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn speaker(&self) -> String {
        self.speaker.borrow().clone()
    }
    pub fn set_speaker(&self, value: String) {
        *self.speaker.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn listener(&self) -> String {
        self.listener.borrow().clone()
    }
    pub fn set_listener(&self, value: String) {
        *self.listener.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}
