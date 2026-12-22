use crate::common::ObjectId;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::messages::ShipEventMessage;
use crate::server::messages::ShipEventMessageBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LaunchCompleteMessage {
    pub this: Weak<Self>,
    pub base: ShipEventMessageBase,
    pub from: Cell<ObjectId>,
}

impl LaunchCompleteMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipEventMessageBase::new(),
            from: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for LaunchCompleteMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}

impl ShipEventMessage for LaunchCompleteMessage {
    fn ship_event_message_base(&self) -> &ShipEventMessageBase {
        &self.base
    }
    fn ship_event_message_rc(&self) -> Rc<dyn ShipEventMessage> {
        self.rc()
    }
}
