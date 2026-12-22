use crate::common::FormattedText;
use crate::common::StringId;
use crate::common::SystemId;
use crate::content::encounters::EncounterObjective;
use crate::content::encounters::EncounterObjectiveBase;
use crate::content::encounters::EncounterObjectiveBaseBase;
use crate::content::encounters::EncounterObjectiveClass;
use crate::content::encounters::EncounterObjectiveFields;
use crate::content::encounters::EncounterText;
use crate::content::encounters::EncounterTextBase;
use crate::content::encounters::IEncounterTextParameters;
use crate::server::ObjectiveKind;
use crate::server::ObjectiveState;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterTimedObjective {
    pub this: Weak<Self>,
    pub base: EncounterObjectiveFields,
    pub seconds: Cell<i32>,
}

impl EncounterTimedObjective {
    pub fn new() -> Rc<Self> {
        let base = EncounterObjectiveFields::new();
        base.base.objective_state.set(ObjectiveState {
            kind: ObjectiveKind::Step,
            queued: true,
            queue_again: true,
            queue_reset: true,
            ..ObjectiveState::default()
        });
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            seconds: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_target_i32_system_id_string_id_vector(
        &self,
        seconds: i32,
        system: SystemId,
        ids_name: StringId,
        position: Vector,
    ) {
        self.encounter_text_base().text.clear();
        if !Self::is_near_origin(position) {
            self.set_target(system, ids_name, position);
        }
        self.seconds.set(seconds);
    }
    pub fn is_near_origin(position: Vector) -> bool {
        position.equal(Vector::new(0.0, 0.0, 0.0), 1.0)
    }
}

impl EncounterText for EncounterTimedObjective {
    fn encounter_text_base(&self) -> &EncounterTextBase {
        &self.base.base.base
    }
    fn encounter_text_rc(&self) -> Rc<dyn EncounterText> {
        self.rc()
    }
    fn get_text(&self, text_parameters: &Rc<dyn IEncounterTextParameters>) -> Rc<FormattedText> {
        let base = self.encounter_text_base();
        if base.text.string_id.get() == StringId::None {
            base.text.begin_mad_lib(base.string_id.get());
            let parameters = base.parameters.borrow().clone();
            for parameter in parameters {
                text_parameters.append_parameter(parameter, &base.text);
            }
            let marker = &self.base.marker;
            if !Self::is_near_origin(marker.position.get()) {
                base.text.append_navigation_marker(marker);
            }
            base.text.append_int(self.seconds.get() as u32);
        }
        base.text.clone()
    }
}

impl EncounterObjectiveBase for EncounterTimedObjective {
    fn encounter_objective_base_base(&self) -> &EncounterObjectiveBaseBase {
        &self.base.base
    }
    fn encounter_objective_base_rc(&self) -> Rc<dyn EncounterObjectiveBase> {
        self.rc()
    }
}

impl EncounterObjective for EncounterTimedObjective {
    fn encounter_objective_base(&self) -> &EncounterObjectiveFields {
        &self.base
    }
    fn encounter_objective_rc(&self) -> Rc<dyn EncounterObjective> {
        self.rc()
    }
    fn get_kind(&self) -> EncounterObjectiveClass {
        EncounterObjectiveClass::Timed
    }
    fn get_position(&self, position: &mut Vector) -> bool {
        let marker = self.base.marker.position.get();
        if Self::is_near_origin(marker) {
            return false;
        }
        *position = marker;
        true
    }
}
