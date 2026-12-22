use crate::common::IdString;
use crate::common::ObjectId;
use crate::content::MissionShip;
use crate::content::NameLimits;
use crate::content::systems::SystemInfo;
use liberty_engine::mathematics::Transform;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionFormation {
    pub this: Weak<Self>,
    pub nickname: RefCell<String>,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub transform: Cell<Transform>,
    pub relative_angle: Cell<f32>,
    pub relative_object: RefCell<String>,
    pub relative_distance: Cell<f32>,
    pub relative_position: Cell<bool>,
    pub has_orientation: Cell<bool>,
    pub arrival_object: RefCell<String>,
    pub arrival_object_id: Cell<ObjectId>,
    pub arrival_index: Cell<i32>,
    pub formation: Cell<IdString>,
    pub ships: RefCell<Vec<Rc<dyn MissionShip>>>,
}

impl MissionFormation {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: RefCell::new(String::new()),
            system: RefCell::new(None),
            transform: Cell::new(Transform::identity()),
            relative_angle: Cell::new(0.0),
            relative_object: RefCell::new(String::new()),
            relative_distance: Cell::new(2500.0),
            relative_position: Cell::new(false),
            has_orientation: Cell::new(false),
            arrival_object: RefCell::new(String::new()),
            arrival_object_id: Cell::new(ObjectId::default()),
            arrival_index: Cell::new(-1),
            formation: Cell::new(IdString::new_name(Some("transport_liberty"))),
            ships: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn nickname(&self) -> String {
        self.nickname.borrow().clone()
    }
    pub fn set_nickname(&self, value: String) {
        *self.nickname.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn relative_object(&self) -> String {
        self.relative_object.borrow().clone()
    }
    pub fn set_relative_object(&self, value: String) {
        *self.relative_object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn arrival_object(&self) -> String {
        self.arrival_object.borrow().clone()
    }
    pub fn set_arrival_object(&self, value: String) {
        *self.arrival_object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn destruct(&self) {
        let ships = self.ships.borrow().clone();
        for ship in ships {
            ship.delete();
        }
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn duplicate(&self) -> Rc<MissionFormation> {
        let copy = MissionFormation::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<MissionFormation>) {
        self.set_nickname(other.nickname());
        let system = other.system.borrow().clone();
        *self.system.borrow_mut() = system;
        self.transform.set(other.transform.get());
        self.relative_angle.set(other.relative_angle.get());
        self.set_relative_object(other.relative_object());
        self.relative_distance.set(other.relative_distance.get());
        self.relative_position.set(other.relative_position.get());
        self.has_orientation.set(other.has_orientation.get());
        self.set_arrival_object(other.arrival_object());
        self.arrival_object_id.set(other.arrival_object_id.get());
        self.arrival_index.set(other.arrival_index.get());
        self.formation.set(other.formation.get());
        if !std::ptr::eq(self, Rc::as_ptr(other)) {
            let ships = self.ships.borrow().clone();
            for ship in ships {
                ship.delete();
            }
            self.ships.borrow_mut().clear();
            let other_ships = other.ships.borrow().clone();
            for ship in other_ships {
                let copy = MissionShip::clone(&*ship);
                self.ships.borrow_mut().push(copy);
            }
        }
    }
}
