use crate::interface::EventIHandler;
use crate::interface::UserCommand;
use indexmap::IndexMap;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EventRegistry {
    pub this: Weak<Self>,
    pub handlers: RefCell<IndexMap<UserCommand, Vec<Rc<dyn EventIHandler>>>>,
    pub current_handler: RefCell<Option<Rc<dyn EventIHandler>>>,
    pub handler_stack: RefCell<Vec<Rc<dyn EventIHandler>>>,
    pub cancel_stack: RefCell<Vec<Rc<dyn EventIHandler>>>,
}

impl EventRegistry {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            handlers: RefCell::new(Default::default()),
            current_handler: RefCell::new(Default::default()),
            handler_stack: RefCell::new(Default::default()),
            cancel_stack: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
