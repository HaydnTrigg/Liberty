use crate::common::FormattedStringIds;
use crate::common::FormattedText;
use crate::common::StringId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::DialogButtons;
use crate::server::players::Player;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PopUpDialogAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub title: Cell<StringId>,
    pub message: Cell<StringId>,
    pub buttons: Cell<DialogButtons>,
}

impl PopUpDialogAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            title: Cell::new(FormattedStringIds::IDS_SPACE),
            message: Cell::new(FormattedStringIds::IDS_SPACE),
            buttons: Cell::new(DialogButtons::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for PopUpDialogAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.title.set(StringId(ini.get_int(0) as u32));
        self.message.set(StringId(ini.get_int(1) as u32));
        if !ini.is_empty(2) {
            let kind = ini.get_string(2);
            if eq_ignore_case(&kind, "YES_NO") {
                self.buttons.set(DialogButtons {
                    yes: true,
                    no: true,
                    ..DialogButtons::default()
                });
            } else if eq_ignore_case(&kind, "YES_NO_LATER") {
                self.buttons.set(DialogButtons {
                    yes: true,
                    no: true,
                    later: true,
                    ..DialogButtons::default()
                });
            } else if eq_ignore_case(&kind, "CLOSE") {
                self.buttons.set(DialogButtons {
                    close: true,
                    ..DialogButtons::default()
                });
            }
        }
    }
    fn execute(&self) {
        let title_text = FormattedText::new();
        title_text.begin_mad_lib(self.title.get());
        let message_text = FormattedText::new();
        message_text.begin_mad_lib(self.message.get());
        Player::pop_up_dialog(
            self.base.mission().mission_base().owner_client.get(),
            &title_text,
            &message_text,
            self.buttons.get(),
        );
    }
}
