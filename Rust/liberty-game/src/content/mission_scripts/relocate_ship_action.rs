use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::content::space::NpcGroups;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RelocateShipAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub ship: RefCell<String>,
    pub transform: Cell<Transform>,
}

impl RelocateShipAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            ship: RefCell::new(String::new()),
            transform: Cell::new(Transform::identity()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn ship(&self) -> String {
        self.ship.borrow().clone()
    }
    pub fn set_ship(&self, value: String) {
        *self.ship.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for RelocateShipAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_ship(ini.get_string(0));
        let z = ini.get_float(3);
        let y = ini.get_float(2);
        let x = ini.get_float(1);
        let mut transform = self.transform.get();
        transform.translation = Vector::new(x, y, z);
        TriggerActionBase::read_orientation(ini, 4, &mut transform);
        self.transform.set(transform);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let id = mission.find_object_id(&self.ship());
        if !id.is_valid() {
            return;
        }
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some() {
            let system = mission.owner_system().get_id();
            let transform = self.transform.get();
            NpcGroups::relocate_ship(id, system, transform.translation, transform.orientation);
        }
    }
}
