use crate::common::StringId;
use crate::content::missions::Mission;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::MissionObjectiveType;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

pub struct IdsObjective {
    pub this: Weak<Self>,
    pub base: MissionObjectiveBase,
}

impl IdsObjective {
    pub fn new(mission: Option<&Rc<dyn Mission>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionObjectiveBase::new(mission.cloned()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<IdsObjective> {
        let copy = IdsObjective::new(self.base_mission().as_ref());
        copy.copy_from_ids_objective(&self.rc());
        copy
    }
    fn base_mission(&self) -> Option<Rc<dyn Mission>> {
        self.mission_objective_base()
            .mission
            .borrow()
            .as_ref()
            .and_then(Weak::upgrade)
    }
    pub fn copy_from_ids_objective(&self, other: &Rc<IdsObjective>) {
        let other_objective: Rc<dyn MissionObjective> = other.clone();
        self.copy_from(&other_objective);
    }
}

impl MissionObjective for IdsObjective {
    fn mission_objective_base(&self) -> &MissionObjectiveBase {
        &self.base
    }
    fn mission_objective_rc(&self) -> Rc<dyn MissionObjective> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.base.text_id.set(StringId::from(ini.get_int(1) as u32));
    }
    fn write(&self, file: &mut String) {
        file.push_str(&format!("{}", self.base.text_id.get().0 as i32));
    }
    fn update_text(&self) -> bool {
        let text = &self.base.objective.text;
        text.clear();
        text.begin_mad_lib(self.base.text_id.get());
        text.append_string(self.base.text_id.get());
        true
    }
    fn get_objective_type(&self) -> MissionObjectiveType {
        MissionObjectiveType::Ids
    }
    fn clone_objective(&self) -> Rc<dyn MissionObjective> {
        IdsObjective::duplicate(self)
    }
}
