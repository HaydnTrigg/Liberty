use crate::common::BaseId;
use crate::common::ObjectId;
use crate::common::StateMachineMessage;
use crate::common::StateMachineMessageBase;
use crate::content::encounters::LootStateMessage;
use crate::content::encounters::LootStateMessageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterLootDockedMessage {
    pub this: Weak<Self>,
    pub base: LootStateMessageBase,
    pub target: BaseId,
}

impl EncounterLootDockedMessage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: LootStateMessageBase::new(),
            target: Default::default(),
        })
    }
    pub fn new_object_ship_target(object: ObjectId, ship: ObjectId, target: BaseId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: LootStateMessageBase {
                base: StateMachineMessageBase::new(),
                object,
                ship,
            },
            target,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StateMachineMessage for EncounterLootDockedMessage {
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
            target: self.target,
        })
    }
}

impl LootStateMessage for EncounterLootDockedMessage {
    fn loot_state_message_base(&self) -> &LootStateMessageBase {
        &self.base
    }
    fn loot_state_message_rc(&self) -> Rc<dyn LootStateMessage> {
        self.rc()
    }
}
