use crate::content::MissionFormation;
use crate::content::MissionShip;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_engine::mathematics::Transform;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SpawnFormationAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub name: RefCell<String>,
    pub transform: Cell<Transform>,
    pub has_position: Cell<bool>,
    pub has_orientation: Cell<bool>,
}

impl SpawnFormationAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            name: RefCell::new(String::new()),
            transform: Cell::new(Transform::identity()),
            has_position: Cell::new(false),
            has_orientation: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn name(&self) -> String {
        self.name.borrow().clone()
    }
    pub fn set_name(&self, value: String) {
        *self.name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for SpawnFormationAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_name(ini.get_string(0));
        let mut transform = self.transform.get();
        let mut has_orientation = self.has_orientation.get();
        self.has_position.set(TriggerActionBase::read_placement(
            ini,
            1,
            &mut transform,
            &mut has_orientation,
        ));
        self.transform.set(transform);
        self.has_orientation.set(has_orientation);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let name = self.name();
        let formations: Vec<Rc<MissionFormation>> =
            mission.mission_base().formations.borrow().clone();
        for wing in formations {
            if name != wing.nickname() {
                continue;
            }
            let ships: Vec<Rc<dyn MissionShip>> = wing.ships.borrow().clone();
            for ship in ships {
                ship.mission_ship_base()
                    .hit_points
                    .set(ship.mission_ship_base().initial_hit_points.get());
            }
            if self.has_position.get() {
                let copy = MissionFormation::duplicate(&wing);
                let mut transform = copy.transform.get();
                transform.translation = self.transform.get().translation;
                if self.has_orientation.get() {
                    transform.orientation = self.transform.get().orientation;
                }
                copy.transform.set(transform);
                mission.spawn_formation(&copy);
            } else {
                mission.spawn_formation(&wing);
            }
            break;
        }
    }
}
