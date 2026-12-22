use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::MissionFormation;
use crate::content::MissionShip;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::RelativePlacement;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SpawnShipRelativeAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub name: RefCell<String>,
    pub relative_object: RefCell<String>,
    pub ship_name: RefCell<String>,
    pub offset: Cell<Transform>,
    pub mode: Cell<RelativePlacement>,
    pub has_name: Cell<bool>,
    pub objectives: Cell<IdString>,
    pub angle: Cell<f32>,
}

impl SpawnShipRelativeAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            name: RefCell::new(String::new()),
            relative_object: RefCell::new(String::new()),
            ship_name: RefCell::new(String::new()),
            offset: Cell::new(Transform::identity()),
            mode: Cell::new(RelativePlacement::default()),
            has_name: Cell::new(false),
            objectives: Cell::new(IdString::new()),
            angle: Cell::new(-1.0),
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
    pub fn relative_object(&self) -> String {
        self.relative_object.borrow().clone()
    }
    pub fn set_relative_object(&self, value: String) {
        *self.relative_object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn ship_name(&self) -> String {
        self.ship_name.borrow().clone()
    }
    pub fn set_ship_name(&self, value: String) {
        *self.ship_name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for SpawnShipRelativeAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_name(ini.get_string(0));
        let mut objectives = self.objectives.get();
        objectives.id = NicknameId::create(Some(&ini.get_string(1)));
        self.objectives.set(objectives);
        self.set_relative_object(ini.get_string(2));
        let kind = ini.get_string(3);
        if eq_ignore_case(&kind, "DIRECTIONAL") {
            self.mode.set(RelativePlacement::Directional);
        } else if eq_ignore_case(&kind, "POINT") {
            self.mode.set(RelativePlacement::Point);
        } else if eq_ignore_case(&kind, "RELATIVE") {
            self.mode.set(RelativePlacement::Relative);
        }
        let z = ini.get_float(6);
        let y = ini.get_float(5);
        let x = ini.get_float(4);
        let mut offset = self.offset.get();
        offset.translation = Vector::new(x, y, z);
        self.offset.set(offset);
        if !ini.is_empty(7) {
            self.angle.set(ini.get_float(7));
            if !ini.is_empty(8) {
                self.has_name.set(true);
                self.set_ship_name(ini.get_string(8));
            }
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let name = self.name();
        let formations: Vec<Rc<MissionFormation>> =
            mission.mission_base().formations.borrow().clone();
        for wing in formations {
            let ships: Vec<Rc<dyn MissionShip>> = wing.ships.borrow().clone();
            for ship in ships {
                if name != ship.nickname() && name != wing.nickname() {
                    continue;
                }
                let copy = MissionFormation::duplicate(&wing);
                copy.ships.borrow_mut().clear();
                let ship_copy = MissionShip::clone(&*ship);
                copy.ships.borrow_mut().push(ship_copy);
                if !self.objectives.get().is_empty() {
                    if self.objectives.get().id
                        != NicknameId::create(Some(TriggerActionBase::NO_OBJECTIVES))
                    {
                        let first = copy.ships.borrow()[0].clone();
                        let mut initial_objectives =
                            first.mission_ship_base().initial_objectives.get();
                        initial_objectives.id = self.objectives.get().id;
                        first
                            .mission_ship_base()
                            .initial_objectives
                            .set(initial_objectives);
                    }
                    let object_id = mission.find_object_id(&self.relative_object());
                    let mut transform = copy.transform.get();
                    TriggerActionBase::place_relative(
                        self.mode.get(),
                        object_id,
                        self.offset.get(),
                        self.angle.get(),
                        &mut transform,
                    );
                    copy.transform.set(transform);
                    if self.has_name.get() {
                        let first = copy.ships.borrow()[0].clone();
                        first.set_nickname(self.ship_name());
                    }
                }
                mission.spawn_formation(&copy);
                break;
            }
        }
    }
}
