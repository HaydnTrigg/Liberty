use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use crate::server::messages::RtcDoneMessage;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CutsceneDoneCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub rtc: RefCell<String>,
}

impl CutsceneDoneCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            rtc: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn rtc(&self) -> String {
        self.rtc.borrow().clone()
    }
    pub fn set_rtc(&self, value: String) {
        *self.rtc.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::FILE_NAME).unwrap_or_default();
    }
}

impl TriggerCondition for CutsceneDoneCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_rtc(ini.get_string(0));
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(done) = message.and_then(message_as::<RtcDoneMessage>) else {
            return false;
        };
        let mission = self.base.mission();
        let rtcs = mission.mission_base_base().rtcs.borrow().clone();
        for running in &rtcs {
            let info = running.info.borrow().clone();
            if let Some(info) = info
                && done.scene == info.rtc.get()
                && eq_ignore_case(&running.file.borrow(), &self.rtc.borrow())
            {
                return true;
            }
        }
        false
    }
}
