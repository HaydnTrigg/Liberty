use crate::common::StringId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::MissionBaseBase;
use crate::content::mission_scripts::MissionState;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ChangeStateAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub state: Cell<MissionState>,
    pub text: Cell<StringId>,
}

impl ChangeStateAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            state: Cell::new(MissionState::Unknown),
            text: Cell::new(MissionBaseBase::DEFAULT_RESULT_TEXT),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for ChangeStateAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.state
            .set(self.base.mission().parse_state(&ini.get_string(0)));
        if !ini.is_empty(1) {
            self.text.set(StringId(ini.get_int(1) as u32));
        }
    }
    fn execute(&self) {
        self.base
            .mission()
            .set_result(self.state.get(), self.text.get());
    }
}
