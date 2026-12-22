use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetNeuroNetHiddenAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub show: Cell<bool>,
    pub objective: Cell<IdString>,
}

impl SetNeuroNetHiddenAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            show: Cell::new(false),
            objective: Cell::new(IdString::new_name(Some(""))),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for SetNeuroNetHiddenAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut objective = self.objective.get();
        objective.id = NicknameId::create(Some(&ini.get_string(0)));
        self.objective.set(objective);
        self.show.set(!ini.get_bool(1));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if self.objective.get().id == NicknameId::create(Some("all")) {
            mission.hide_objectives();
            return;
        }
        mission.mission_base_base().nav_path.reset();
        mission.show_objective(self.objective.get(), self.show.get());
    }
}
