use crate::content::TextObjective;
use crate::content::encounters::EncounterGroup;
use crate::content::encounters::EncounterObjectiveKind;
use crate::content::encounters::EncounterText;
use crate::content::encounters::EncounterTextBase;
use crate::content::encounters::IEncounterTextParameters;
use crate::content::missions::Mission;
use crate::content::missions::MissionObjective;
use crate::content::random_missions::RandomMission;
use crate::server::ObjectiveKind;
use crate::server::ObjectiveState;
use std::cell::Cell;
use std::rc::Rc;

pub struct EncounterObjectiveBaseBase {
    pub base: EncounterTextBase,
    pub objective_state: Cell<ObjectiveState>,
    pub objective_kind: Cell<EncounterObjectiveKind>,
}

impl EncounterObjectiveBaseBase {
    pub fn new() -> Self {
        Self {
            base: EncounterTextBase::new(),
            objective_state: Cell::new(ObjectiveState {
                kind: ObjectiveKind::Step,
                queued: true,
                logged: true,
                ..ObjectiveState::default()
            }),
            objective_kind: Cell::new(EncounterObjectiveKind::None),
        }
    }
}

impl Default for EncounterObjectiveBaseBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait EncounterObjectiveBase: EncounterText {
    fn encounter_objective_base_base(&self) -> &EncounterObjectiveBaseBase;
    fn encounter_objective_base_rc(&self) -> Rc<dyn EncounterObjectiveBase>;
    fn create(
        &self,
        mission: &Rc<dyn RandomMission>,
        group: &Rc<dyn EncounterGroup>,
    ) -> Rc<dyn MissionObjective> {
        encounter_objective_base_create(self, mission, group)
    }
}

pub fn encounter_objective_base_create<This: EncounterObjectiveBase + ?Sized>(
    this: &This,
    mission: &Rc<dyn RandomMission>,
    group: &Rc<dyn EncounterGroup>,
) -> Rc<dyn MissionObjective> {
    let owner: Rc<dyn Mission> = mission.clone();
    let text = TextObjective::new(Some(&owner));
    text.set_state(this.encounter_objective_base_base().objective_state.get());
    let parameters: Rc<dyn IEncounterTextParameters> = group.clone();
    text.text.copy_from(&this.get_text(&parameters));
    text.base.hidden.set(false);
    text
}
