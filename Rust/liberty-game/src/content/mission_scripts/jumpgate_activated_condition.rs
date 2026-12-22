use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::messages::JumpgateActivatedMessage;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct JumpgateActivatedCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub gate: RefCell<String>,
    pub gate_id: Cell<ObjectId>,
}

impl JumpgateActivatedCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            gate: RefCell::new(String::new()),
            gate_id: Cell::new(ObjectId::default()),
        });
        condition.set_gate(String::new());
        condition.gate_id.set(ObjectId::none());
        condition
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn gate(&self) -> String {
        self.gate.borrow().clone()
    }
    pub fn set_gate(&self, value: String) {
        *self.gate.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for JumpgateActivatedCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_gate(ini.get_string(0));
        self.gate_id
            .set(ObjectId::from_nickname(Some(&self.gate())));
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        message
            .and_then(message_as::<JumpgateActivatedMessage>)
            .is_some_and(|activated| activated.gate == self.gate_id.get())
    }
}
