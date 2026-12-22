use crate::common::IdString;
use crate::content::CountedReference;
use crate::content::DirectiveList;
use crate::content::GoodCount;
use crate::content::NameLimits;
use crate::content::meta_behaviors::MetaBehavior;
use crate::server::ShipAiDirectivePriority;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionShipBase {
    pub this: Weak<Self>,
    pub nickname: RefCell<String>,
    pub npc_nickname: Cell<IdString>,
    pub labels: RefCell<Vec<u32>>,
    pub jumper: Cell<bool>,
    pub original_jump_flag: Cell<bool>,
    pub object_list_priority: Cell<ShipAiDirectivePriority>,
    pub random_name: Cell<bool>,
    pub initial_objectives: Cell<IdString>,
    pub objectives: Rc<DirectiveList>,
    pub initial_meta_behavior: Cell<IdString>,
    pub behavior: Rc<CountedReference<dyn MetaBehavior>>,
    pub cargo: RefCell<Vec<GoodCount>>,
    pub hit_points: Cell<i32>,
    pub initial_hit_points: Cell<i32>,
    pub radius: Cell<f32>,
}

impl MissionShipBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            nickname: RefCell::new(String::new()),
            npc_nickname: Cell::new(IdString::new()),
            labels: RefCell::new(Vec::new()),
            jumper: Cell::new(false),
            original_jump_flag: Cell::new(false),
            object_list_priority: Cell::new(ShipAiDirectivePriority::HoldFire),
            random_name: Cell::new(false),
            initial_objectives: Cell::new(IdString::new()),
            objectives: DirectiveList::new(),
            initial_meta_behavior: Cell::new(IdString::new()),
            behavior: CountedReference::new(),
            cargo: RefCell::new(Vec::new()),
            hit_points: Cell::new(-1),
            initial_hit_points: Cell::new(-1),
            radius: Cell::new(7.0),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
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

impl Default for MissionShipBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait MissionShip: Any {
    fn mission_ship_base(&self) -> &MissionShipBase;
    fn mission_ship_rc(&self) -> Rc<dyn MissionShip>;
    fn destruct(&self) {
        mission_ship_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn nickname(&self) -> String {
        self.mission_ship_base().nickname.borrow().clone()
    }
    fn set_nickname(&self, value: String) {
        *self.mission_ship_base().nickname.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    fn clone(&self) -> Rc<dyn MissionShip> {
        let copy = MissionShipBase::new_rc();
        copy.copy_from(&self.mission_ship_rc());
        copy
    }
    fn copy_from(&self, other: &Rc<dyn MissionShip>) {
        let base = self.mission_ship_base();
        let other_base = other.mission_ship_base();
        self.set_nickname(other.nickname());
        base.npc_nickname.set(other_base.npc_nickname.get());
        let labels = other_base.labels.borrow().clone();
        base.labels.borrow_mut().clear();
        base.labels.borrow_mut().extend(labels);
        base.jumper.set(other_base.jumper.get());
        base.original_jump_flag
            .set(other_base.original_jump_flag.get());
        base.object_list_priority
            .set(other_base.object_list_priority.get());
        base.random_name.set(other_base.random_name.get());
        base.initial_objectives
            .set(other_base.initial_objectives.get());
        base.objectives.copy_from(&other_base.objectives);
        base.initial_meta_behavior
            .set(other_base.initial_meta_behavior.get());
        base.behavior.assign(&other_base.behavior);
        let cargo = other_base.cargo.borrow().clone();
        base.cargo.borrow_mut().clear();
        base.cargo.borrow_mut().extend(cargo);
        base.hit_points.set(other_base.hit_points.get());
        base.initial_hit_points
            .set(other_base.initial_hit_points.get());
        base.radius.set(other_base.radius.get());
    }
}

pub fn mission_ship_destruct<This: MissionShip + ?Sized>(this: &This) {
    let base = this.mission_ship_base();
    base.behavior.release();
    base.objectives.base.borrow_mut().clear();
}

impl MissionShip for MissionShipBase {
    fn mission_ship_base(&self) -> &MissionShipBase {
        self
    }
    fn mission_ship_rc(&self) -> Rc<dyn MissionShip> {
        self.rc()
    }
}
