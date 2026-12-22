use crate::common::ArchetypeId;
use crate::common::EquipmentItemVector;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::mission_scripts::trigger_action_destruct;
use crate::server::GameApi;
use crate::server::players::Player;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SetShipAndLoadoutAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub loadout: Rc<EquipmentItemVector>,
    pub ship: Cell<ArchetypeId>,
}

impl SetShipAndLoadoutAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            loadout: EquipmentItemVector::new(),
            ship: Cell::new(ArchetypeId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for SetShipAndLoadoutAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn destruct(&self) {
        self.loadout.delete();
        trigger_action_destruct(self);
    }
    fn read(&self, ini: &mut IniReader) {
        if !ini.is_empty(0) && !eq_ignore_case(&ini.get_string(0), "none") {
            let mut ship = self.ship.get();
            GameApi::get_ship_id(&mut ship, Some(&ini.get_string(0)));
            self.ship.set(ship);
        }
        if !ini.is_empty(1) && !eq_ignore_case(&ini.get_string(1), "none") {
            let mut id = 0;
            if GameApi::get_loadout_id(&mut id, Some(&ini.get_string(1))) {
                GameApi::get_loadout(&self.loadout, id);
            }
        }
    }
    fn execute(&self) {
        Player::set_ship_and_loadout(
            self.base.mission().mission_base().owner_client.get(),
            self.ship.get(),
            &self.loadout,
        );
    }
}
