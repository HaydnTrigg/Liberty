use crate::common::SystemId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::messages::ShipEventMessage;
use crate::server::messages::ShipEventMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct JumpInCompleteMessage {
    pub this: Weak<Self>,
    pub base: ShipEventMessageBase,
    pub system: Cell<SystemId>,
}

impl JumpInCompleteMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipEventMessageBase::new(),
            system: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for JumpInCompleteMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}

impl ShipEventMessage for JumpInCompleteMessage {
    fn ship_event_message_base(&self) -> &ShipEventMessageBase {
        &self.base
    }
    fn ship_event_message_rc(&self) -> Rc<dyn ShipEventMessage> {
        self.rc()
    }
}
