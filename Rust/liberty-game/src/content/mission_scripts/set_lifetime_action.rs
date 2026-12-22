use crate::common::NicknameId;
use crate::content::NameLimits;
use crate::content::NpcShip;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetLifetimeAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub ship: RefCell<String>,
    pub lifetime: Cell<f32>,
}

impl SetLifetimeAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            ship: RefCell::new(String::new()),
            lifetime: Cell::new(1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn ship(&self) -> String {
        self.ship.borrow().clone()
    }
    pub fn set_ship(&self, value: String) {
        *self.ship.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for SetLifetimeAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_ship(ini.get_string(0));
        self.lifetime.set(ini.get_float(1));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if let Some(npc) = mission.find_ship_nickname(&self.ship()) {
            npc.despawn_time.set(self.lifetime.get());
            npc.despawn_timer.set(self.lifetime.get());
            return;
        }
        let label = NicknameId::create(Some(&self.ship()));
        let ships: Vec<Rc<NpcShip>> = mission
            .mission_base()
            .npc_ships
            .borrow()
            .values()
            .cloned()
            .collect();
        for ship in ships {
            if ship.has_label(label) {
                ship.despawn_time.set(self.lifetime.get());
                ship.despawn_timer.set(self.lifetime.get());
            }
        }
    }
}
