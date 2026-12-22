use crate::common::FormattedStringIds;
use crate::common::FormattedText;
use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::StringId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::GameApi;
use crate::server::MissionMessageType;
use crate::server::players::Player;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SaveAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub save_point: Cell<IdString>,
    pub text: Cell<StringId>,
}

impl SaveAction {
    pub const IDS_GAME_SAVED: StringId = StringId(1890);
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            save_point: Cell::new(IdString::new()),
            text: Cell::new(FormattedStringIds::IDS_SPACE),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for SaveAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut save_point = self.save_point.get();
        save_point.id = NicknameId::create(Some(&ini.get_string(0)));
        self.save_point.set(save_point);
        if !ini.is_empty(1) {
            self.text.set(StringId(ini.get_int(1) as u32));
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        mission.mission_base().at_save_point.set(true);
        mission
            .mission_base_base()
            .save_trigger
            .set(self.save_point.get());
        let message = FormattedText::new();
        message.begin_mad_lib(Self::IDS_GAME_SAVED);
        Player::display_mission_message(
            mission.mission_base().owner_client.get(),
            &message,
            MissionMessageType::Objective,
            true,
        );
        GameApi::save(mission.mission_base().owner_client.get(), self.text.get());
    }
}
