use crate::common::FormattedStringIds;
use crate::common::StringId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::MissionMessageType;
use crate::server::players::Player;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetOfferAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub text: Cell<StringId>,
}

impl SetOfferAction {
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

impl TriggerAction for SetOfferAction {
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
        let offer = mission.mission_base().mission_offer.clone();
        offer.clear();
        offer.begin_mad_lib(self.text.get());
        if offer.string_id.get() != FormattedStringIds::IDS_SPACE
            && offer.string_id.get() != StringId::None
        {
            Player::display_mission_message(
                mission.mission_base().owner_client.get(),
                &offer,
                MissionMessageType::History,
                true,
            );
        }
        mission.update_objectives();
    }
}
