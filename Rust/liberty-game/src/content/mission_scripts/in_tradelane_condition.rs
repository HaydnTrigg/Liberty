use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::server::ControllerMessage;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct InTradelaneCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub object: RefCell<String>,
    pub in_lane: Cell<bool>,
}

impl InTradelaneCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            object: RefCell::new(String::new()),
            in_lane: Cell::new(true),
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

impl TriggerCondition for InTradelaneCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.in_lane.set(ini.get_bool(0));
        self.set_object(ini.get_string(1));
    }
    fn test(&self, _message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_none()
            || mission.required_owner_player().ship.borrow().is_none()
        {
            return false;
        }
        let object = self.object();
        let ship: Option<Rc<dyn NpcDirectives>> =
            if eq_ignore_case(PlayerShip::SCRIPT_NICKNAME, &object) {
                mission
                    .required_owner_player()
                    .ship
                    .borrow()
                    .clone()
                    .map(|ship| ship as Rc<dyn NpcDirectives>)
            } else {
                mission
                    .find_ship_nickname(&object)
                    .map(|ship| ship as Rc<dyn NpcDirectives>)
            };
        ship.is_some_and(|ship| ship.in_trade_lane() == self.in_lane.get())
    }
}
