use crate::common::FormattedTextNavigationMarker;
use crate::content::NameLimits;
use crate::content::missions::Mission;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::MissionObjectiveType;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ReputationInstanceObjective {
    pub this: Weak<Self>,
    pub base: MissionObjectiveBase,
    pub object: RefCell<String>,
    pub marker: Rc<FormattedTextNavigationMarker>,
}

impl ReputationInstanceObjective {
    pub fn new(mission: Option<&Rc<dyn Mission>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionObjectiveBase::new(mission.cloned()),
            object: RefCell::new(String::new()),
            marker: FormattedTextNavigationMarker::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn object(&self) -> String {
        self.object.borrow().clone()
    }
    pub fn set_object(&self, value: String) {
        *self.object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn duplicate(&self) -> Rc<ReputationInstanceObjective> {
        let copy = ReputationInstanceObjective::new(self.base_mission().as_ref());
        copy.copy_from_reputation_instance_objective(&self.rc());
        copy
    }
    fn base_mission(&self) -> Option<Rc<dyn Mission>> {
        self.mission_objective_base()
            .mission
            .borrow()
            .as_ref()
            .and_then(Weak::upgrade)
    }
    pub fn copy_from_reputation_instance_objective(&self, other: &Rc<ReputationInstanceObjective>) {
        let other_objective: Rc<dyn MissionObjective> = other.clone();
        self.copy_from(&other_objective);
        self.set_object(other.object());
        self.marker.copy_from(&other.marker);
    }
}

impl MissionObjective for ReputationInstanceObjective {
    fn mission_objective_base(&self) -> &MissionObjectiveBase {
        &self.base
    }
    fn mission_objective_rc(&self) -> Rc<dyn MissionObjective> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut text_id = self.base.text_id.get();
        MissionObjectiveBase::read_nav_marker(ini, &self.marker, &mut text_id);
        self.base.text_id.set(text_id);
        self.set_object(ini.get_string(7));
    }
    fn write(&self, file: &mut String) {
        MissionObjectiveBase::write_nav_marker(file, &self.marker, self.base.text_id.get());
        file.push_str(", ");
        file.push_str(&self.object());
    }
    fn update_text(&self) -> bool {
        let id = self.required_mission().find_object_id(&self.object());

        let mut reputation = -1;
        if id.is_valid() && !SpaceObjects::get_reputation(id, &mut reputation) {
            reputation = -1;
        }

        let text = &self.base.objective.text;
        text.clear();
        text.begin_mad_lib(self.base.text_id.get());
        text.append_reputation_instance(reputation);
        text.append_navigation_marker(&self.marker);
        true
    }
    fn get_objective_type(&self) -> MissionObjectiveType {
        MissionObjectiveType::ReputationInstance
    }
    fn clone_objective(&self) -> Rc<dyn MissionObjective> {
        ReputationInstanceObjective::duplicate(self)
    }
}
