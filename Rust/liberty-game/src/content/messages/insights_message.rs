use crate::content::messages::ShipObjectMessage;
use crate::content::messages::ShipObjectMessageBase;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct InsightsMessage {
    pub this: Weak<Self>,
    pub base: ShipObjectMessageBase,
}

impl InsightsMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipObjectMessageBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for InsightsMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}

impl ShipObjectMessage for InsightsMessage {
    fn ship_object_message_base(&self) -> &ShipObjectMessageBase {
        &self.base
    }
    fn ship_object_message_rc(&self) -> Rc<dyn ShipObjectMessage> {
        self.rc()
    }
}
