use crate::common::ObjectId;
use crate::common::StateMachineMessage;
use crate::common::StateMachineMessageBase;
use crate::content::encounters::BattleTrigger;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TriggerMessage {
    pub this: Weak<Self>,
    pub base: StateMachineMessageBase,
    pub trigger: BattleTrigger,
    pub last: bool,
    pub ship: ObjectId,
    pub group: i32,
}

impl TriggerMessage {
    pub fn new(trigger: BattleTrigger, last: bool, ship: ObjectId, group: i32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StateMachineMessageBase::new(),
            trigger,
            last,
            ship,
            group,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StateMachineMessage for TriggerMessage {
    fn state_machine_message_base(&self) -> &StateMachineMessageBase {
        &self.base
    }
    fn state_machine_message_rc(&self) -> Rc<dyn StateMachineMessage> {
        self.rc()
    }
    fn memberwise_clone(&self) -> Rc<dyn StateMachineMessage> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: self.base.clone(),
            trigger: self.trigger,
            last: self.last,
            ship: self.ship,
            group: self.group,
        })
    }
}
