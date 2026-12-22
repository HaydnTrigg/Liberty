use crate::common::ClientId;
use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayerLaunchedMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub system: Cell<SystemId>,
    pub client: Cell<ClientId>,
    pub dock_object: Cell<ObjectId>,
    pub dock_index: Cell<i32>,
}

impl PlayerLaunchedMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            system: Cell::new(Default::default()),
            client: Cell::new(Default::default()),
            dock_object: Cell::new(Default::default()),
            dock_index: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for PlayerLaunchedMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
