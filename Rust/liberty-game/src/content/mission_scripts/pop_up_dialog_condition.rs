use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use crate::server::DialogButton;
use crate::server::messages::PopUpDialogMessage;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PopUpDialogCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub button: Cell<DialogButton>,
}

impl PopUpDialogCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            button: Cell::new(DialogButton::None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerCondition for PopUpDialogCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let name =
            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::LONG_NAME).unwrap_or_default();
        if eq_ignore_case(&name, "YES") {
            self.button.set(DialogButton::Yes);
        } else if eq_ignore_case(&name, "NO") {
            self.button.set(DialogButton::No);
        } else if eq_ignore_case(&name, "LATER") {
            self.button.set(DialogButton::Later);
        } else if eq_ignore_case(&name, "CLOSE") {
            self.button.set(DialogButton::Close);
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        message
            .and_then(message_as::<PopUpDialogMessage>)
            .is_some_and(|pop_up| {
                self.button.get() != DialogButton::None && pop_up.button.get() == self.button.get()
            })
    }
}
