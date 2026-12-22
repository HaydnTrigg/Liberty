use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::CommResult;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CommCompleteMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub sender: Cell<ObjectId>,
    pub receiver: Cell<ObjectId>,
    pub system: Cell<SystemId>,
    pub line: Cell<u32>,
    pub result: Cell<CommResult>,
}

impl CommCompleteMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            sender: Cell::new(Default::default()),
            receiver: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
            line: Cell::new(Default::default()),
            result: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for CommCompleteMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
