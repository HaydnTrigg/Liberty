use crate::common::ObjectId;
use crate::common::StateMachineMessage;
use crate::common::StateMachineMessageBase;
use crate::content::encounters::LootStateMessage;
use crate::content::encounters::LootStateMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterLootDestroyedMessage {
    pub this: Weak<Self>,
    pub base: LootStateMessageBase,
}

impl EncounterLootDestroyedMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: LootStateMessageBase::new(),
        })
    }
    pub fn new_object_ship(object: ObjectId, ship: ObjectId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: LootStateMessageBase {
                base: StateMachineMessageBase::new(),
                object,
                ship,
            },
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StateMachineMessage for EncounterLootDestroyedMessage {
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

impl LootStateMessage for EncounterLootDestroyedMessage {
    fn loot_state_message_base(&self) -> &LootStateMessageBase {
        &self.base
    }
    fn loot_state_message_rc(&self) -> Rc<dyn LootStateMessage> {
        self.rc()
    }
}
