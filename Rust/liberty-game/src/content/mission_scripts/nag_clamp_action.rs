use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NagClampAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub clamp: Cell<bool>,
}

impl NagClampAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            clamp: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for NagClampAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.clamp.set(ini.get_bool(0));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let ships: Vec<_> = mission
            .mission_base()
            .npc_ships
            .borrow()
            .values()
            .cloned()
            .collect();
        for ship in ships {
            ship.set_quiet(self.clamp.get());
        }
        mission.mission_base_base().nags.quiet.set(self.clamp.get());
    }
}
