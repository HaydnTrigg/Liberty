use crate::common::ReputationGroupId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::server::Reputations;
use crate::server::players::Player;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetReputationAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub object: RefCell<String>,
    pub faction: Cell<ReputationGroupId>,
    pub value: Cell<f32>,
}

impl SetReputationAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            object: RefCell::new(String::new()),
            faction: Cell::new(ReputationGroupId::default()),
            value: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn object(&self) -> String {
        self.object.borrow().clone()
    }
    pub fn set_object(&self, value: String) {
        *self.object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for SetReputationAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_object(ini.get_string(0));
        let mut faction = self.faction.get();
        Reputations::get_reputation_group(&mut faction, Some(&ini.get_string(1)));
        self.faction.set(faction);
        if Numbers::is_number(&ini.get_string(2)) {
            self.value.set(ini.get_float(2));
        } else {
            let mission = self.base.mission();
            self.value.set(
                mission.get_reputation_value(
                    &NameLimits::cut(Some(&ini.get_string(2)), NameLimits::LONG_NAME)
                        .unwrap_or_default(),
                ),
            );
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let object = self.object();
        let id = mission.find_object_id(&object);
        let player = object == PlayerShip::SCRIPT_NICKNAME;
        if !id.is_valid() && !player {
            return;
        }
        if self.faction.get() == ReputationGroupId::default() {
            return;
        }
        let mut reputation = 0;
        let result =
            if player && ContentPlayer::find(mission.mission_base().owner_client.get()).is_some() {
                Player::get_reputation(mission.mission_base().owner_client.get(), &mut reputation)
            } else {
                SpaceObjects::get_reputation(id, &mut reputation)
            };
        if result {
            Reputations::set_reputation(reputation, self.faction.get(), self.value.get());
        }
    }
}
