use crate::common::ai::BehaviorType;
use crate::common::ai::BehaviorTypes;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::ShipAi;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EnableManeuverAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub maneuver: Cell<BehaviorType>,
    pub enable: Cell<bool>,
}

impl EnableManeuverAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            maneuver: Cell::new(BehaviorType::None),
            enable: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for EnableManeuverAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.maneuver
            .set(BehaviorTypes::get_behavior_id(Some(&ini.get_string(0))));
        self.enable.set(ini.get_bool(1));
    }
    fn execute(&self) {
        ShipAi::enable_maneuver(
            self.base.mission().required_owner_player().get_ship_id(),
            self.maneuver.get(),
            self.enable.get(),
        );
    }
}
