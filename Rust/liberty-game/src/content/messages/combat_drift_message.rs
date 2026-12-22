use crate::content::messages::ShipSystemMessage;
use crate::content::messages::ShipSystemMessageBase;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CombatDriftMessage {
    pub this: Weak<Self>,
    pub base: ShipSystemMessageBase,
}

impl CombatDriftMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipSystemMessageBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllerMessage for CombatDriftMessage {
    fn controller_message_base(&self) -> &ControllerMessageBase {
        &self.base.base
    }
    fn controller_message_rc(&self) -> Rc<dyn ControllerMessage> {
        self.rc()
    }
}

impl ShipSystemMessage for CombatDriftMessage {
    fn ship_system_message_base(&self) -> &ShipSystemMessageBase {
        &self.base
    }
    fn ship_system_message_rc(&self) -> Rc<dyn ShipSystemMessage> {
        self.rc()
    }
}
