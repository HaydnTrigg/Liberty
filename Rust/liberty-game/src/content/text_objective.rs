use crate::common::FormattedText;
use crate::content::missions::Mission;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::MissionObjectiveType;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

pub struct TextObjective {
    pub this: Weak<Self>,
    pub base: MissionObjectiveBase,
    pub text: Rc<FormattedText>,
}

impl TextObjective {
    pub fn new(mission: Option<&Rc<dyn Mission>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionObjectiveBase::new(mission.cloned()),
            text: FormattedText::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<TextObjective> {
        let copy = TextObjective::new(self.base_mission().as_ref());
        copy.copy_from_text_objective(&self.rc());
        copy
    }
    fn base_mission(&self) -> Option<Rc<dyn Mission>> {
        self.mission_objective_base()
            .mission
            .borrow()
            .as_ref()
            .and_then(Weak::upgrade)
    }
    pub fn copy_from_text_objective(&self, other: &Rc<TextObjective>) {
        let other_objective: Rc<dyn MissionObjective> = other.clone();
        self.copy_from(&other_objective);
        self.text.copy_from(&other.text);
    }
}

impl MissionObjective for TextObjective {
    fn mission_objective_base(&self) -> &MissionObjectiveBase {
        &self.base
    }
    fn mission_objective_rc(&self) -> Rc<dyn MissionObjective> {
        self.rc()
    }
    fn destruct(&self) {
        self.text.delete();
        crate::content::missions::mission_objective_destruct(self);
    }
    fn read(&self, _ini: &mut IniReader) {}
    fn write(&self, _file: &mut String) {}
    fn update_text(&self) -> bool {
        let text = &self.base.objective.text;
        text.clear();
        text.copy_from(&self.text);
        true
    }
    fn get_objective_type(&self) -> MissionObjectiveType {
        MissionObjectiveType::Text
    }
    fn clone_objective(&self) -> Rc<dyn MissionObjective> {
        TextObjective::duplicate(self)
    }
}
