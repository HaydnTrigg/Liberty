use crate::content::MissionRtc;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct AddCutsceneAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub file: RefCell<String>,
    pub repeatable: Cell<bool>,
}

impl AddCutsceneAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            file: RefCell::new(String::new()),
            repeatable: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn file(&self) -> String {
        self.file.borrow().clone()
    }
    pub fn set_file(&self, value: String) {
        *self.file.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::FILE_NAME).unwrap_or_default();
    }
}

impl TriggerAction for AddCutsceneAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_file(ini.get_string(0));
        if !ini.is_empty(1) && eq_ignore_case(&ini.get_string(1), "repeatable") {
            self.repeatable.set(true);
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let rtc = MissionRtc::new();
        rtc.set_file(self.file());
        rtc.repeatable.set(self.repeatable.get());
        mission.start_rtc(&rtc);
        mission.mission_base_base().rtcs.borrow_mut().push(rtc);
    }
}
