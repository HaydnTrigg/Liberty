use crate::common::FormattedText;
use crate::common::FormattedTextNavigationMarker;
use crate::common::StringId;
use crate::common::SystemId;
use crate::content::encounters::EncounterObjectiveBase;
use crate::content::encounters::EncounterObjectiveBaseBase;
use crate::content::encounters::EncounterObjectiveClass;
use crate::content::encounters::EncounterObjectsObjective;
use crate::content::encounters::EncounterText;
use crate::content::encounters::EncounterTextBase;
use crate::content::encounters::EncounterTimedObjective;
use crate::content::encounters::IEncounterTextParameters;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterObjectiveFields {
    pub this: Weak<Self>,
    pub base: EncounterObjectiveBaseBase,
    pub marker: Rc<FormattedTextNavigationMarker>,
}

impl EncounterObjectiveFields {
    pub const MARKER_VALUE: StringId = StringId(1101);
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: EncounterObjectiveBaseBase::new(),
            marker: FormattedTextNavigationMarker::new(),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn new_text(text: &Rc<dyn EncounterText>) -> Self {
        let value = Self::new();
        let other = text.encounter_text_base();
        let own = &value.base.base;
        own.string_id.set(other.string_id.get());
        let parameters = other.parameters.borrow().clone();
        let mut list = own.parameters.borrow_mut();
        list.clear();
        list.extend(parameters);
        drop(list);
        value
    }
    pub fn new_text_rc(text: &Rc<dyn EncounterText>) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new_text(text);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Default for EncounterObjectiveFields {
    fn default() -> Self {
        Self::new()
    }
}

pub trait EncounterObjective: EncounterObjectiveBase {
    fn encounter_objective_base(&self) -> &EncounterObjectiveFields;
    fn encounter_objective_rc(&self) -> Rc<dyn EncounterObjective>;
    fn get_kind(&self) -> EncounterObjectiveClass {
        encounter_objective_get_kind(self)
    }
    fn get_system(&self, system: &mut SystemId) -> bool {
        *system = self.encounter_objective_base().marker.system.get();
        true
    }
    fn set_target(&self, system: SystemId, ids_name: StringId, position: Vector) {
        encounter_objective_set_target(self, system, ids_name, position)
    }
    fn get_position(&self, position: &mut Vector) -> bool {
        encounter_objective_get_position(self, position)
    }
    fn set_position(&self, position: Vector) {
        self.encounter_objective_base()
            .marker
            .position
            .set(position);
    }
}

impl dyn EncounterObjective {
    pub fn as_objects_objective(self: &Rc<Self>) -> Rc<EncounterObjectsObjective> {
        (self.clone() as Rc<dyn Any>)
            .downcast::<EncounterObjectsObjective>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."))
    }
    pub fn as_timed_objective(self: &Rc<Self>) -> Rc<EncounterTimedObjective> {
        (self.clone() as Rc<dyn Any>)
            .downcast::<EncounterTimedObjective>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."))
    }
}

pub fn encounter_objective_get_kind<This: EncounterObjective + ?Sized>(
    _this: &This,
) -> EncounterObjectiveClass {
    EncounterObjectiveClass::Place
}

pub fn encounter_objective_set_target<This: EncounterObjective + ?Sized>(
    this: &This,
    system: SystemId,
    ids_name: StringId,
    position: Vector,
) {
    let marker = &this.encounter_objective_base().marker;
    marker.system.set(system);
    marker.ids_name.set(ids_name);
    marker.position.set(position);
}

pub fn encounter_objective_get_position<This: EncounterObjective + ?Sized>(
    this: &This,
    position: &mut Vector,
) -> bool {
    *position = this.encounter_objective_base().marker.position.get();
    true
}

pub fn encounter_objective_get_text<This: EncounterObjective + ?Sized>(
    this: &This,
    text_parameters: &Rc<dyn IEncounterTextParameters>,
) -> Rc<FormattedText> {
    let base = this.encounter_text_base();
    if base.text.string_id.get() == StringId::None {
        base.text.begin_mad_lib(base.string_id.get());
        let parameters = base.parameters.borrow().clone();
        for parameter in parameters {
            text_parameters.append_parameter(parameter, &base.text);
        }
        base.text
            .append_navigation_marker(&this.encounter_objective_base().marker);
    }
    base.text.clone()
}

impl EncounterText for EncounterObjectiveFields {
    fn encounter_text_base(&self) -> &EncounterTextBase {
        &self.base.base
    }
    fn encounter_text_rc(&self) -> Rc<dyn EncounterText> {
        self.rc()
    }
    fn get_text(&self, text_parameters: &Rc<dyn IEncounterTextParameters>) -> Rc<FormattedText> {
        encounter_objective_get_text(self, text_parameters)
    }
}

impl EncounterObjectiveBase for EncounterObjectiveFields {
    fn encounter_objective_base_base(&self) -> &EncounterObjectiveBaseBase {
        &self.base
    }
    fn encounter_objective_base_rc(&self) -> Rc<dyn EncounterObjectiveBase> {
        self.rc()
    }
}

impl EncounterObjective for EncounterObjectiveFields {
    fn encounter_objective_base(&self) -> &EncounterObjectiveFields {
        self
    }
    fn encounter_objective_rc(&self) -> Rc<dyn EncounterObjective> {
        self.rc()
    }
}
