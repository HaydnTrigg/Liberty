use crate::content::missions::Mission;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::MissionObjectiveType;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NumberObjective {
    pub this: Weak<Self>,
    pub base: MissionObjectiveBase,
    pub number: Cell<u32>,
}

impl NumberObjective {
    pub fn new(mission: Option<&Rc<dyn Mission>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionObjectiveBase::new(mission.cloned()),
            number: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<NumberObjective> {
        let copy = NumberObjective::new(self.base_mission().as_ref());
        copy.copy_from_number_objective(&self.rc());
        copy
    }
    fn base_mission(&self) -> Option<Rc<dyn Mission>> {
        self.mission_objective_base()
            .mission
            .borrow()
            .as_ref()
            .and_then(Weak::upgrade)
    }
    pub fn copy_from_number_objective(&self, other: &Rc<NumberObjective>) {
        let other_objective: Rc<dyn MissionObjective> = other.clone();
        self.copy_from(&other_objective);
        self.number.set(other.number.get());
    }
}

impl MissionObjective for NumberObjective {
    fn mission_objective_base(&self) -> &MissionObjectiveBase {
        &self.base
    }
    fn mission_objective_rc(&self) -> Rc<dyn MissionObjective> {
        self.rc()
    }
    fn read(&self, _ini: &mut IniReader) {}
    fn write(&self, _file: &mut String) {}
    fn update_text(&self) -> bool {
        let text = &self.base.objective.text;
        text.clear();
        text.begin_mad_lib(self.base.text_id.get());
        text.append_int(self.number.get());
        true
    }
    fn get_objective_type(&self) -> MissionObjectiveType {
        MissionObjectiveType::Number
    }
    fn clone_objective(&self) -> Rc<dyn MissionObjective> {
        NumberObjective::duplicate(self)
    }
}
