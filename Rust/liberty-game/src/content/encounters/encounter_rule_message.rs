use crate::common::StateMachineMessage;
use crate::common::StateMachineMessageBase;
use crate::common::state_machine_message_destruct;
use crate::content::comms::GcsCopyableSequence;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterRuleMessage {
    pub this: Weak<Self>,
    pub base: StateMachineMessageBase,
    pub rule: RefCell<Rc<dyn GcsCopyableSequence>>,
}

impl EncounterRuleMessage {
    pub fn new(sequence: &Rc<dyn GcsCopyableSequence>) -> Rc<Self> {
        let rule = sequence.clone_sequence();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StateMachineMessageBase::new(),
            rule: RefCell::new(rule),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StateMachineMessage for EncounterRuleMessage {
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
            rule: RefCell::new(self.rule.borrow().clone()),
        })
    }
    fn destruct(&self) {
        let rule = self.rule.borrow().clone();
        rule.delete();
        state_machine_message_destruct(self);
    }
    fn copy_owned_data(&self) {
        let rule = self.rule.borrow().clone_sequence();
        *self.rule.borrow_mut() = rule;
    }
}
