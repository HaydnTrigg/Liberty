use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use crate::server::GameApi;
use crate::server::messages::CommCompleteMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CommCompleteCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub sender: RefCell<String>,
    pub comm_line_id: Cell<u32>,
    pub sender_id: Cell<ObjectId>,
}

impl CommCompleteCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            sender: RefCell::new(String::new()),
            comm_line_id: Cell::new(0),
            sender_id: Cell::new(ObjectId::default()),
        });
        condition.set_sender(String::new());
        condition.comm_line_id.set(0);
        condition.sender_id.set(ObjectId::none());
        condition
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn sender(&self) -> String {
        self.sender.borrow().clone()
    }
    pub fn set_sender(&self, value: String) {
        *self.sender.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for CommCompleteCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.comm_line_id
            .set(GameApi::get_nickname_id(Some(&ini.get_string(0))));
        if !ini.is_empty(1) {
            self.set_sender(ini.get_string(1));
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(done) = message.and_then(message_as::<CommCompleteMessage>) else {
            return false;
        };
        if self.sender.borrow().is_empty() {
            return done.line.get() == self.comm_line_id.get();
        }
        let sender = self.sender();
        self.sender_id
            .set(self.base.mission().find_ship_id(&sender));
        self.sender_id.get().is_valid()
            && done.line.get() == self.comm_line_id.get()
            && done.sender.get() == self.sender_id.get()
    }
    fn activate(&self) {
        if !self.sender.borrow().is_empty() {
            let sender = self.sender();
            self.sender_id
                .set(self.base.mission().find_ship_id(&sender));
        }
    }
}
