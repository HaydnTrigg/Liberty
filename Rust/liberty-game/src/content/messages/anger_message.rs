use crate::common::ObjectId;
use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct AngerMessage {
    pub this: Weak<Self>,
    pub base: ControllerMessageBase,
    pub hostile: Cell<bool>,
    pub player_ship: Cell<ObjectId>,
    pub object: Cell<ObjectId>,
    pub system: Cell<SystemId>,
}

impl AngerMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            hostile: Cell::new(Default::default()),
            player_ship: Cell::new(Default::default()),
            object: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for AngerMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}
