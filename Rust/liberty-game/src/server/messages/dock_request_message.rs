use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DockRequestMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub ship: Cell<ObjectId>,
    pub target: Cell<ObjectId>,
    pub system: Cell<SystemId>,
    pub no_timeout: Cell<bool>,
}

impl DockRequestMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            ship: Cell::new(Default::default()),
            target: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
            no_timeout: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for DockRequestMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
