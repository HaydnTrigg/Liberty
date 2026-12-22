use crate::common::FormattedTextNavigationMarker;
use crate::common::IniReaderExtensionsTrait;
use crate::common::StringId;
use crate::common::SystemId;
use crate::content::missions::Mission;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::MissionObjectiveType;
use crate::content::missions::format_f6;
use crate::content::players::ContentPlayer;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ObjectObjectiveBase {
    pub this: Weak<Self>,
    pub base: MissionObjectiveBase,
    pub reputation: Cell<i32>,
    pub system: Cell<SystemId>,
    pub marker: Rc<FormattedTextNavigationMarker>,
}

impl ObjectObjectiveBase {
    pub fn new(mission: Option<&Rc<dyn Mission>>) -> Self {
        Self {
            this: Weak::new(),
            base: MissionObjectiveBase::new(mission.cloned()),
            reputation: Cell::new(-1),
            system: Cell::new(SystemId::default()),
            marker: FormattedTextNavigationMarker::new(),
        }
    }
    pub fn new_rc(mission: Option<&Rc<dyn Mission>>) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(mission);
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

pub trait ObjectObjective: MissionObjective {
    fn object_objective_base(&self) -> &ObjectObjectiveBase;
    fn object_objective_rc(&self) -> Rc<dyn ObjectObjective>;
    fn clone(&self) -> Rc<dyn ObjectObjective> {
        let mission = self
            .mission_objective_base()
            .mission
            .borrow()
            .as_ref()
            .and_then(Weak::upgrade);
        let copy = ObjectObjectiveBase::new_rc(mission.as_ref());
        copy.copy_from_object_objective(&self.object_objective_rc());
        copy
    }
    fn copy_from_object_objective(&self, other: &Rc<dyn ObjectObjective>) {
        let other_objective: Rc<dyn MissionObjective> = other.clone();
        self.copy_from(&other_objective);
        let base = self.object_objective_base();
        let other_base = other.object_objective_base();
        base.reputation.set(other_base.reputation.get());
        base.system.set(other_base.system.get());
        base.marker.copy_from(&other_base.marker);
    }
}

pub fn object_objective_get_objective_type<This: ObjectObjective + ?Sized>(
    _this: &This,
) -> MissionObjectiveType {
    MissionObjectiveType::Object
}

pub fn object_objective_clone_objective<This: ObjectObjective + ?Sized>(
    this: &This,
) -> Rc<dyn MissionObjective> {
    this.clone()
}

pub fn object_objective_ead<This: ObjectObjective + ?Sized>(this: &This, ini: &mut IniReader) {
    let base = this.object_objective_base();
    base.base.text_id.set(StringId(ini.get_int(1) as u32));
    base.system.set(SystemId::new(ini.get_int(2) as u32));
    base.reputation.set(ini.get_int(3));
    base.marker.ids_name.set(StringId(ini.get_int(4) as u32));
    base.marker.system.set(SystemId::new(ini.get_int(5) as u32));
    let z = ini.get_number(8) as f32;
    let y = ini.get_number(7) as f32;
    let x = ini.get_number(6) as f32;
    base.marker.position.set(Vector::new(x, y, z));
}

pub fn object_objective_write<This: ObjectObjective + ?Sized>(this: &This, file: &mut String) {
    let base = this.object_objective_base();
    file.push_str(&format!("{}, ", base.base.text_id.get().0 as i32));
    file.push_str(&format!("{}, ", base.system.get()));
    file.push_str(&format!("{}, ", base.reputation.get() as u32));
    file.push_str(&format!("{}, ", base.marker.ids_name.get().0 as i32));
    file.push_str(&format!("{}, ", base.marker.system.get()));
    let position = base.marker.position.get();
    file.push_str(&format!(
        "{}, {}, {} ",
        format_f6(position.x),
        format_f6(position.y),
        format_f6(position.z)
    ));
    file.push_str("END");
}

pub fn object_objective_update_text<This: ObjectObjective + ?Sized>(this: &This) -> bool {
    let base = this.object_objective_base();
    let text = &base.base.objective.text;
    text.clear();
    text.begin_mad_lib(base.base.text_id.get());
    text.append_system(base.system.get());
    if ContentPlayer::find(this.required_mission().mission_base().owner_client.get()).is_some()
        && this.required_player().ship.borrow().is_some()
        && base.reputation.get() != -1
    {
        text.append_reputation_instance(base.reputation.get());
    }
    text.append_navigation_marker(&base.marker);
    true
}

impl MissionObjective for ObjectObjectiveBase {
    fn mission_objective_base(&self) -> &MissionObjectiveBase {
        &self.base
    }
    fn mission_objective_rc(&self) -> Rc<dyn MissionObjective> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        object_objective_ead(self, ini)
    }
    fn write(&self, file: &mut String) {
        object_objective_write(self, file)
    }
    fn update_text(&self) -> bool {
        object_objective_update_text(self)
    }
    fn get_objective_type(&self) -> MissionObjectiveType {
        object_objective_get_objective_type(self)
    }
    fn clone_objective(&self) -> Rc<dyn MissionObjective> {
        object_objective_clone_objective(self)
    }
}

impl ObjectObjective for ObjectObjectiveBase {
    fn object_objective_base(&self) -> &ObjectObjectiveBase {
        self
    }
    fn object_objective_rc(&self) -> Rc<dyn ObjectObjective> {
        self.rc()
    }
}
