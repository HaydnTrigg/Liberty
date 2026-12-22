use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PilotParametersAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub flees: Cell<bool>,
    pub ship: RefCell<String>,
}

impl PilotParametersAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            flees: Cell::new(true),
            ship: RefCell::new(String::new()),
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

impl TriggerAction for PilotParametersAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_ship(ini.get_string(0));
        self.flees
            .set(!eq_ignore_case(&ini.get_string(1), "no_flee"));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if let Some(npc) = mission.find_ship_nickname(&self.ship()) {
            mission.set_pilot_parameters(npc, self.flees.get());
        }
    }
}
