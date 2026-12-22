use crate::common::BaseId;
use crate::common::StringId;
use crate::content::NameLimits;
use crate::content::missions::Mission;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::MissionObjectiveType;
use crate::server::GameApi;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BaseObjective {
    pub this: Weak<Self>,
    pub base: MissionObjectiveBase,
    pub base_2: Cell<BaseId>,
}

impl BaseObjective {
    pub fn new(mission: Option<&Rc<dyn Mission>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionObjectiveBase::new(mission.cloned()),
            base_2: Cell::new(BaseId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<BaseObjective> {
        let copy = BaseObjective::new(self.base_mission().as_ref());
        copy.copy_from_base_objective(&self.rc());
        copy
    }
    fn base_mission(&self) -> Option<Rc<dyn Mission>> {
        self.mission_objective_base()
            .mission
            .borrow()
            .as_ref()
            .and_then(Weak::upgrade)
    }
    pub fn copy_from_base_objective(&self, other: &Rc<BaseObjective>) {
        let other_objective: Rc<dyn MissionObjective> = other.clone();
        self.copy_from(&other_objective);
        self.base_2.set(other.base_2.get());
    }
}

impl MissionObjective for BaseObjective {
    fn mission_objective_base(&self) -> &MissionObjectiveBase {
        &self.base
    }
    fn mission_objective_rc(&self) -> Rc<dyn MissionObjective> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let value =
            NameLimits::cut(Some(&ini.get_string(1)), NameLimits::LONG_NAME).unwrap_or_default();
        if MissionObjectiveBase::starts_like_number(&value) {
            self.base_2.set(BaseId::new(ini.get_int(1) as u32));
        } else {
            let mut base = self.base_2.get();
            GameApi::get_base_id(&mut base, Some(&value));
            self.base_2.set(base);
        }
        self.base.text_id.set(StringId::from(ini.get_int(2) as u32));
    }
    fn write(&self, file: &mut String) {
        file.push_str(&format!("{}, ", self.base_2.get()));
        file.push_str(&format!("{}", self.base.text_id.get().0 as i32));
    }
    fn update_text(&self) -> bool {
        let text = &self.base.objective.text;
        text.clear();
        text.begin_mad_lib(self.base.text_id.get());
        text.append_base(self.base_2.get());
        true
    }
    fn get_objective_type(&self) -> MissionObjectiveType {
        MissionObjectiveType::Base
    }
    fn clone_objective(&self) -> Rc<dyn MissionObjective> {
        BaseObjective::duplicate(self)
    }
}
