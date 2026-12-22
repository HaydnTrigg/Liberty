use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::messages::ShipRequestMessage;
use crate::server::messages::ShipRequestMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DockCancelMessage {
    pub this: Weak<Self>,
    pub base: ShipRequestMessageBase,
}

impl DockCancelMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipRequestMessageBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for DockCancelMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}

impl ShipRequestMessage for DockCancelMessage {
    fn ship_request_message_base(&self) -> &ShipRequestMessageBase {
        &self.base
    }
    fn ship_request_message_rc(&self) -> Rc<dyn ShipRequestMessage> {
        self.rc()
    }
}
