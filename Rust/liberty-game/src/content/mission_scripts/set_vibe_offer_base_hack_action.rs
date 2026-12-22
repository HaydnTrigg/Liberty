use crate::common::ObjectId;
use crate::content::ReputationScale;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::server::Reputations;
use crate::server::players::Player;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetVibeOfferBaseHackAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub base_2: Cell<ObjectId>,
}

impl SetVibeOfferBaseHackAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            base_2: Cell::new(ObjectId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for SetVibeOfferBaseHackAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.base_2
            .set(ObjectId::from_nickname(Some(&ini.get_string(0))));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let owner_client = mission.mission_base().owner_client.get();
        if mission.mission_base().owner_player.borrow().is_some()
            && ContentPlayer::find(owner_client).is_some()
            && mission.required_owner_player().ship.borrow().is_some()
        {
            let mut base_reputation = -1;
            let mut player_reputation = -1;
            if SpaceObjects::get_solar_reputation(self.base_2.get(), &mut base_reputation)
                && Player::get_reputation(owner_client, &mut player_reputation)
            {
                Reputations::set_attitude(
                    base_reputation,
                    player_reputation,
                    ReputationScale::FRIENDLY_MAXIMUM,
                );
            }
        }
    }
}
