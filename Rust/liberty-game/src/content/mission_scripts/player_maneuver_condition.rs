use crate::common::ObjectId;
use crate::common::ai::BehaviorType;
use crate::common::ai::BehaviorTypes;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::players::ContentPlayer;
use crate::server::ControllerMessage;
use crate::server::ShipAi;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayerManeuverCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub maneuver: Cell<BehaviorType>,
    pub target: RefCell<String>,
    pub inverse: Cell<bool>,
    pub target_id: Cell<ObjectId>,
}

impl PlayerManeuverCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            maneuver: Cell::new(BehaviorType::default()),
            target: RefCell::new(String::new()),
            inverse: Cell::new(false),
            target_id: Cell::new(ObjectId::default()),
        });
        condition.set_target(String::new());
        condition.inverse.set(false);
        condition.target_id.set(ObjectId::none());
        condition
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn target(&self) -> String {
        self.target.borrow().clone()
    }
    pub fn set_target(&self, value: String) {
        *self.target.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for PlayerManeuverCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.maneuver
            .set(BehaviorTypes::get_behavior_id(Some(&ini.get_string(0))));
        if !ini.is_empty(1) {
            self.set_target(ini.get_string(1));
            if self.target.borrow().contains("inverse") {
                self.inverse.set(true);
            }
        }
    }
    fn test(&self, _message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        let mut result = false;
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some() {
            let ship = mission.required_owner_player().get_ship_id();
            let behavior = ShipAi::get_behavior_id(ship);
            let mut targeted = ObjectId::none();
            SpaceObjects::get_target(ship, &mut targeted);
            if behavior == self.maneuver.get() {
                if behavior == BehaviorType::Formation {
                    let player = mission.required_owner_player().ship.borrow().clone();
                    let target_ship = mission.find_ship(targeted);
                    if let (Some(target_ship), Some(player)) = (target_ship, player)
                        && target_ship.npc_directives_base().leader.get()
                            == player.npc_directives_base().leader.get()
                    {
                        result = true;
                    }
                } else if self.target_id.get() == ObjectId::none()
                    || targeted == self.target_id.get()
                {
                    result = true;
                }
            }
        }
        if self.inverse.get() { !result } else { result }
    }
    fn activate(&self) {
        if !self.target.borrow().is_empty() {
            let target = self.target();
            self.target_id
                .set(self.base.mission().find_ship_id(&target));
        }
    }
}
