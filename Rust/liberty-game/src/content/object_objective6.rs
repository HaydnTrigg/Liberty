use crate::content::missions::Mission;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::MissionObjectiveType;
use crate::content::missions::ObjectObjective;
use crate::content::missions::ObjectObjectiveBase;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

pub struct ObjectObjective6 {
    pub this: Weak<Self>,
    pub base: ObjectObjectiveBase,
}

impl ObjectObjective6 {
    pub fn new(mission: Option<&Rc<dyn Mission>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ObjectObjectiveBase::new(mission),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clone_default(&self) -> Rc<ObjectObjective6> {
        let mission = self
            .mission_objective_base()
            .mission
            .borrow()
            .as_ref()
            .and_then(Weak::upgrade);
        let copy = ObjectObjective6::new(mission.as_ref());
        copy.copy_from_object_objective6(&self.rc());
        copy
    }
    pub fn copy_from_object_objective6(&self, other: &Rc<ObjectObjective6>) {
        let other_objective: Rc<dyn ObjectObjective> = other.clone();
        self.copy_from_object_objective(&other_objective);
    }
}

impl MissionObjective for ObjectObjective6 {
    fn mission_objective_base(&self) -> &MissionObjectiveBase {
        &self.base.base
    }
    fn mission_objective_rc(&self) -> Rc<dyn MissionObjective> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        crate::content::missions::object_objective_ead(self, ini)
    }
    fn write(&self, file: &mut String) {
        crate::content::missions::object_objective_write(self, file)
    }
    fn update_text(&self) -> bool {
        crate::content::missions::object_objective_update_text(self)
    }
    fn get_objective_type(&self) -> MissionObjectiveType {
        MissionObjectiveType::Object6
    }
    fn clone_objective(&self) -> Rc<dyn MissionObjective> {
        self.clone_default()
    }
}

impl ObjectObjective for ObjectObjective6 {
    fn object_objective_base(&self) -> &ObjectObjectiveBase {
        &self.base
    }
    fn object_objective_rc(&self) -> Rc<dyn ObjectObjective> {
        self.rc()
    }
}
