use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::content::space::NpcGroups;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetOrientationAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub object: RefCell<String>,
    pub orientation: Cell<Quaternion>,
}

impl SetOrientationAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            object: RefCell::new(String::new()),
            orientation: Cell::new(Quaternion::default()),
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
}

impl TriggerAction for SetOrientationAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_object(ini.get_string(0));
        let mut orientation = self.orientation.get();
        orientation.w = ini.get_float(1);
        orientation.x = ini.get_float(2);
        orientation.y = ini.get_float(3);
        orientation.z = ini.get_float(4);
        self.orientation.set(orientation);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let id = mission.find_object_id(&self.object());
        if !id.is_valid() {
            return;
        }
        let mut position = Vector::default();
        let mut current = Matrix3::default();
        SpaceObjects::get_location_orientation(id, &mut position, &mut current);
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some()
            && let Some(system) = mission.required_owner_player().get_system()
        {
            NpcGroups::relocate_ship(
                id,
                system.get_id(),
                position,
                Matrix3::from_quaternion(self.orientation.get()),
            );
        }
    }
}
