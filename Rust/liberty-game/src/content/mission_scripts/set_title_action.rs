use crate::common::StringId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetTitleAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub text: Cell<StringId>,
}

impl SetTitleAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            text: Cell::new(StringId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for SetTitleAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.text.set(StringId(ini.get_int(0) as u32));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        mission.mission_base().mission_title.clear();
        mission
            .mission_base()
            .mission_title
            .begin_mad_lib(self.text.get());
        mission.update_objectives();
    }
}
