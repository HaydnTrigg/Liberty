use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::server::space::SpaceObjectsLootInfo;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionLootBase {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub id: Cell<ObjectId>,
    pub loot: Rc<SpaceObjectsLootInfo>,
    pub relative_object: RefCell<String>,
    pub relative_offset: Cell<Vector>,
    pub relative_position: Cell<bool>,
    pub labels: RefCell<Vec<u32>>,
    pub is_mission_loot: Cell<bool>,
}

impl MissionLootBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            name: RefCell::new(String::new()),
            id: Cell::new(ObjectId::default()),
            loot: SpaceObjectsLootInfo::new(),
            relative_object: RefCell::new(String::new()),
            relative_offset: Cell::new(Vector::default()),
            relative_position: Cell::new(false),
            labels: RefCell::new(Vec::new()),
            is_mission_loot: Cell::new(false),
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

impl Default for MissionLootBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait MissionLoot: Any {
    fn mission_loot_base(&self) -> &MissionLootBase;
    fn mission_loot_rc(&self) -> Rc<dyn MissionLoot>;
    fn name(&self) -> String {
        self.mission_loot_base().name.borrow().clone()
    }
    fn set_name(&self, value: String) {
        *self.mission_loot_base().name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    fn relative_object(&self) -> String {
        self.mission_loot_base().relative_object.borrow().clone()
    }
    fn set_relative_object(&self, value: String) {
        *self.mission_loot_base().relative_object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    fn clone(&self) -> Rc<dyn MissionLoot> {
        let copy = MissionLootBase::new_rc();
        copy.copy_from(&self.mission_loot_rc());
        copy
    }
    fn copy_from(&self, other: &Rc<dyn MissionLoot>) {
        let base = self.mission_loot_base();
        let other_base = other.mission_loot_base();
        self.set_name(other.name());
        base.id.set(other_base.id.get());
        base.loot.copy_from(&other_base.loot);
        self.set_relative_object(other.relative_object());
        base.relative_offset.set(other_base.relative_offset.get());
        base.relative_position
            .set(other_base.relative_position.get());
        let labels = other_base.labels.borrow().clone();
        base.labels.borrow_mut().clear();
        base.labels.borrow_mut().extend(labels);
        base.is_mission_loot.set(other_base.is_mission_loot.get());
    }
    fn has_label(&self, label: u32) -> bool {
        self.mission_loot_base().labels.borrow().contains(&label)
    }
}

impl MissionLoot for MissionLootBase {
    fn mission_loot_base(&self) -> &MissionLootBase {
        self
    }
    fn mission_loot_rc(&self) -> Rc<dyn MissionLoot> {
        self.rc()
    }
}
