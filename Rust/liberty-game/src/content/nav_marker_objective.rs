use crate::common::FormattedTextNavigationMarker;
use crate::content::missions::Mission;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::MissionObjectiveType;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

pub struct NavMarkerObjective {
    pub this: Weak<Self>,
    pub base: MissionObjectiveBase,
    pub marker: Rc<FormattedTextNavigationMarker>,
}

impl NavMarkerObjective {
    pub fn new(mission: Option<&Rc<dyn Mission>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionObjectiveBase::new(mission.cloned()),
            marker: FormattedTextNavigationMarker::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<NavMarkerObjective> {
        let copy = NavMarkerObjective::new(self.base_mission().as_ref());
        copy.copy_from_nav_marker_objective(&self.rc());
        copy
    }
    fn base_mission(&self) -> Option<Rc<dyn Mission>> {
        self.mission_objective_base()
            .mission
            .borrow()
            .as_ref()
            .and_then(Weak::upgrade)
    }
    pub fn copy_from_nav_marker_objective(&self, other: &Rc<NavMarkerObjective>) {
        let other_objective: Rc<dyn MissionObjective> = other.clone();
        self.copy_from(&other_objective);
        self.marker.copy_from(&other.marker);
    }
}

impl MissionObjective for NavMarkerObjective {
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
    }
    fn write(&self, file: &mut String) {
        MissionObjectiveBase::write_nav_marker(file, &self.marker, self.base.text_id.get());
    }
    fn update_text(&self) -> bool {
        let text = &self.base.objective.text;
        text.clear();
        text.begin_mad_lib(self.base.text_id.get());
        text.append_navigation_marker(&self.marker);
        true
    }
    fn get_objective_type(&self) -> MissionObjectiveType {
        MissionObjectiveType::NavMarker
    }
    fn clone_objective(&self) -> Rc<dyn MissionObjective> {
        NavMarkerObjective::duplicate(self)
    }
}
