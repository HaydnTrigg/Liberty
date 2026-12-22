use crate::common::ObjectId;
use crate::common::ai::BehaviorType;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::server::ShipAi;
use crate::server::ShipAiOperation;
use crate::server::ShipAiWaitForPlayerManeuverDirective;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcWaitForPlayerManeuverDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub operation: Rc<ShipAiWaitForPlayerManeuverDirective>,
    pub maneuver: RefCell<String>,
}

impl NpcWaitForPlayerManeuverDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            operation: ShipAiWaitForPlayerManeuverDirective::new(),
            maneuver: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn maneuver(&self) -> String {
        self.maneuver.borrow().clone()
    }
    pub fn set_maneuver(&self, value: String) {
        *self.maneuver.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::SHORT_NAME).unwrap_or_default();
    }
}

impl NpcDirective for NpcWaitForPlayerManeuverDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let player_ship_id =
            NpcDirectiveBase::find_directive_object(npc, PlayerShip::SCRIPT_NICKNAME);
        if player_ship_id == ObjectId::none() {
            return true;
        }

        if ShipAi::get_behavior_id(player_ship_id) == BehaviorType::Formation {
            let ship = ContentPlayer::require_by_ship(player_ship_id).get_ship();
            if let Some(ship) = ship
                && npc.npc_directives_base().leader.get() == ship.base.leader.get()
            {
                npc.next_directive();
                return true;
            }
        }

        let operation: Rc<dyn ShipAiOperation> = self.operation.clone();
        NpcDirectiveBase::set_default_priority(&operation, npc);
        npc.submit_directive(&operation)
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_maneuver(ini.get_string(0));
        *self.operation.maneuver.borrow_mut() = Some(self.maneuver());
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::WaitForPlayerManeuver
    }
}
