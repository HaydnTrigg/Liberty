use crate::common::ObjectId;
use crate::common::StateMachineMessage;
use crate::common::StateMachineMessageBase;
use crate::content::encounters::ShipStateMessage;
use crate::content::encounters::ShipStateMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterShipLastDestroyedMessage {
    pub this: Weak<Self>,
    pub base: ShipStateMessageBase,
}

impl EncounterShipLastDestroyedMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipStateMessageBase::new(),
        })
    }
    pub fn new_object(object: ObjectId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipStateMessageBase {
                base: StateMachineMessageBase::new(),
                object,
            },
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StateMachineMessage for EncounterShipLastDestroyedMessage {
    fn state_machine_message_base(&self) -> &StateMachineMessageBase {
        &self.base.base
    }
    fn state_machine_message_rc(&self) -> Rc<dyn StateMachineMessage> {
        self.rc()
    }
    fn memberwise_clone(&self) -> Rc<dyn StateMachineMessage> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: self.base.clone(),
        })
    }
}

impl ShipStateMessage for EncounterShipLastDestroyedMessage {
    fn ship_state_message_base(&self) -> &ShipStateMessageBase {
        &self.base
    }
    fn ship_state_message_rc(&self) -> Rc<dyn ShipStateMessage> {
        self.rc()
    }
}
