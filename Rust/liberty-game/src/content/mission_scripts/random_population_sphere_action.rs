use crate::common::SystemId;
use crate::content::SpacePop;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RandomPopulationSphereAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub center: Cell<Vector>,
    pub radius: Cell<f32>,
    pub enabled: Cell<bool>,
}

impl RandomPopulationSphereAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            center: Cell::new(Vector::default()),
            radius: Cell::new(0.0),
            enabled: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for RandomPopulationSphereAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut center = self.center.get();
        center.x = ini.get_float(0);
        center.y = ini.get_float(1);
        center.z = ini.get_float(2);
        self.center.set(center);
        self.radius.set(ini.get_float(3));
        let value = ini.get_string(4);
        if eq_ignore_case(&value, "on") {
            self.enabled.set(true);
        } else if eq_ignore_case(&value, "off") {
            self.enabled.set(false);
        }
    }
    fn execute(&self) {
        if self.enabled.get() {
            SpacePop::remove_encounter_zone(SystemId::none(), self.center.get(), self.radius.get());
        } else {
            SpacePop::add_encounter_zone(SystemId::none(), self.center.get(), self.radius.get());
        }
    }
}
