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
pub struct SetNeuroNetStateAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub objective: Cell<IdString>,
    pub state: Cell<ObjectiveState>,
}

impl SetNeuroNetStateAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            objective: Cell::new(IdString::new_name(Some(""))),
            state: Cell::new(ObjectiveState {
                kind: ObjectiveKind::Inactive,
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

impl TriggerAction for SetNeuroNetStateAction {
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

        let value = ini.get_string(1);
        if eq_ignore_case("ACTIVE", &value) {
            self.state.set(ObjectiveState {
                kind: ObjectiveKind::Active,
                ..Default::default()
            });
        } else if eq_ignore_case("INACTIVE", &value) {
            self.state.set(ObjectiveState {
                kind: ObjectiveKind::Inactive,
                ..Default::default()
            });
        } else if eq_ignore_case("COMPLETE", &value) {
            self.state.set(ObjectiveState {
                kind: ObjectiveKind::Done,
                ..Default::default()
            });
        } else if eq_ignore_case("FAILED", &value) {
            self.state.set(ObjectiveState {
                kind: ObjectiveKind::Failed,
                ..Default::default()
            });
        }
    }
    fn execute(&self) {
        self.base
            .mission()
            .set_objective_state(self.objective.get(), self.state.get());
    }
}
