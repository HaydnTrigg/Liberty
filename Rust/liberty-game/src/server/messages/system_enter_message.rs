use crate::common::ClientId;
use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SystemEnterMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub system: Cell<SystemId>,
    pub from_system: Cell<SystemId>,
    pub client: Cell<ClientId>,
    pub gate: Cell<ObjectId>,
    pub position: Cell<Vector>,
}

impl SystemEnterMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            system: Cell::new(Default::default()),
            from_system: Cell::new(Default::default()),
            client: Cell::new(Default::default()),
            gate: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for SystemEnterMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
