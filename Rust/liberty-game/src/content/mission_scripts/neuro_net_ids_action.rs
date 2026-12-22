use crate::common::FormattedStringIds;
use crate::common::FormattedText;
use crate::common::StringId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::MissionMessageType;
use crate::server::players::Player;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NeuroNetIdsAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub text_ids: Cell<StringId>,
    pub r#type: Cell<MissionMessageType>,
}

impl NeuroNetIdsAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            text_ids: Cell::new(FormattedStringIds::IDS_SPACE),
            r#type: Cell::new(MissionMessageType::ObjectiveHistory),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for NeuroNetIdsAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.text_ids.set(StringId(ini.get_int(0) as u32));
        if !ini.is_empty(1) {
            let kind = ini.get_string(1);
            if eq_ignore_case(&kind, "OBJECTIVE") {
                self.r#type.set(MissionMessageType::Objective);
            } else if eq_ignore_case(&kind, "HISTORY") {
                self.r#type.set(MissionMessageType::History);
            } else if eq_ignore_case(&kind, "OBJECTIVE_HISTORY") {
                self.r#type.set(MissionMessageType::ObjectiveHistory);
            }
        }
    }
    fn execute(&self) {
        let text = FormattedText::new();
        text.begin_mad_lib(self.text_ids.get());
        Player::display_mission_message(
            self.base.mission().mission_base().owner_client.get(),
            &text,
            self.r#type.get(),
            true,
        );
    }
}
