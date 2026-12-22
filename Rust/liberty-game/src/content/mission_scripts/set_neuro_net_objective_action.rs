use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::ObjectiveKind;
use crate::server::ObjectiveState;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetNeuroNetObjectiveAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub objective: Cell<IdString>,
    pub state: Cell<ObjectiveState>,
}

impl SetNeuroNetObjectiveAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            objective: Cell::new(IdString::new_name(Some(""))),
            state: Cell::new(ObjectiveState {
                kind: ObjectiveKind::Step,
                queued: true,
                logged: true,
                ..Default::default()
            }),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for SetNeuroNetObjectiveAction {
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

        if !ini.is_empty(1) {
            let kind = ini.get_string(1);
            if eq_ignore_case(&kind, "HISTORY") {
                self.state.set(ObjectiveState {
                    kind: ObjectiveKind::Step,
                    logged: true,
                    repeat_changes: true,
                    ..Default::default()
                });
            } else if eq_ignore_case(&kind, "OBJECTIVE") {
                self.state.set(ObjectiveState {
                    kind: ObjectiveKind::Step,
                    queued: true,
                    repeat_changes: true,
                    ..Default::default()
                });
            } else if eq_ignore_case(&kind, "OBJECTIVE_HISTORY") {
                self.state.set(ObjectiveState {
                    kind: ObjectiveKind::Step,
                    queued: true,
                    logged: true,
                    repeat_changes: true,
                    ..Default::default()
                });
            }
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        mission.mission_base_base().nav_path.reset();
        mission.hide_objectives();
        mission.set_objective_state(self.objective.get(), self.state.get());
        mission.show_objective(self.objective.get(), true);
        mission.update_objectives();
    }
}
