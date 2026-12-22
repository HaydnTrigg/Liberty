use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ActivateTriggerAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub target: Cell<IdString>,
}

impl ActivateTriggerAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            target: Cell::new(IdString::new_name(Some(""))),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for ActivateTriggerAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut target = self.target.get();
        target.id = NicknameId::create(Some(&ini.get_string(0)));
        self.target.set(target);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        mission
            .mission_base_base()
            .pending_triggers
            .borrow_mut()
            .entry(self.target.get().id)
            .or_insert(self.base.trigger.get().id);
    }
}
