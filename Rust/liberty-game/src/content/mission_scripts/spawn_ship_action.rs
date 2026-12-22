use crate::common::IdString;
use crate::common::NicknameId;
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
pub struct SpawnShipAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub name: RefCell<String>,
    pub transform: Cell<Transform>,
    pub has_position: Cell<bool>,
    pub has_orientation: Cell<bool>,
    pub objectives: Cell<IdString>,
}

impl SpawnShipAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            name: RefCell::new(String::new()),
            transform: Cell::new(Transform::identity()),
            has_position: Cell::new(false),
            has_orientation: Cell::new(false),
            objectives: Cell::new(IdString::new()),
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

impl TriggerAction for SpawnShipAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_name(ini.get_string(0));
        if !ini.is_empty(1) {
            let mut objectives = self.objectives.get();
            objectives.id = NicknameId::create(Some(&ini.get_string(1)));
            self.objectives.set(objectives);
            let mut transform = self.transform.get();
            let mut has_orientation = self.has_orientation.get();
            self.has_position.set(TriggerActionBase::read_placement(
                ini,
                2,
                &mut transform,
                &mut has_orientation,
            ));
            self.transform.set(transform);
            self.has_orientation.set(has_orientation);
        }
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
            let copy = MissionFormation::duplicate(&wing);
            let ships: Vec<Rc<dyn MissionShip>> = copy.ships.borrow().clone();
            for ship in ships {
                ship.mission_ship_base()
                    .hit_points
                    .set(ship.mission_ship_base().initial_hit_points.get());
            }
            if !self.objectives.get().is_empty() {
                if self.objectives.get().id
                    != NicknameId::create(Some(TriggerActionBase::NO_OBJECTIVES))
                {
                    let first = copy.ships.borrow()[0].clone();
                    let mut initial_objectives = first.mission_ship_base().initial_objectives.get();
                    initial_objectives.id = self.objectives.get().id;
                    first
                        .mission_ship_base()
                        .initial_objectives
                        .set(initial_objectives);
                }
                let mut transform = copy.transform.get();
                if self.has_position.get() {
                    copy.relative_position.set(false);
                    transform.translation = self.transform.get().translation;
                }
                if self.has_orientation.get() {
                    transform.orientation = self.transform.get().orientation;
                }
                copy.transform.set(transform);
            }
            mission.spawn_formation(&copy);
            return;
        }
    }
}
