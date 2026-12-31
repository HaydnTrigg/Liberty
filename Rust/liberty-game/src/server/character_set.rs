use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CharacterId;
use crate::common::CollisionGroupState;
use crate::common::Costume;
use crate::common::EquipmentItemList;
use crate::common::RoomId;
use crate::common::StringId;
use crate::common::SystemId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy, Default)]
pub struct CharacterSet;

pub struct CharacterSetCharacterInfo {
    pub this: Weak<Self>,
    pub id: RefCell<CharacterId>,
    pub is_restart: Cell<bool>,
    pub is_auto_save: Cell<bool>,
    pub in_use: Cell<bool>,
    pub name: RefCell<String>,
    pub description: RefCell<String>,
    pub description_ids: Cell<StringId>,
    pub file_time_low: Cell<u32>,
    pub file_time_high: Cell<u32>,
    pub ship_archetype: Cell<ArchetypeId>,
    pub money: Cell<u32>,
    pub hull_status: Cell<f32>,
    pub equipment: Rc<EquipmentItemList>,
    pub collision_groups: RefCell<Vec<CollisionGroupState>>,
    pub system: Cell<SystemId>,
    pub base_2: Cell<BaseId>,
    pub room: Cell<RoomId>,
    pub voice: Cell<u32>,
    pub rank: Cell<u32>,
    pub story: Cell<bool>,
    pub comm_costume: RefCell<Costume>,
    pub base_costume: RefCell<Costume>,
}

impl CharacterSetCharacterInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: RefCell::new(CharacterId::default()),
            is_restart: Cell::new(false),
            is_auto_save: Cell::new(false),
            in_use: Cell::new(false),
            name: RefCell::new(String::new()),
            description: RefCell::new(String::new()),
            description_ids: Cell::new(StringId::default()),
            file_time_low: Cell::new(0),
            file_time_high: Cell::new(0),
            ship_archetype: Cell::new(ArchetypeId::default()),
            money: Cell::new(0),
            hull_status: Cell::new(0.0),
            equipment: EquipmentItemList::new(),
            collision_groups: RefCell::new(Vec::new()),
            system: Cell::new(SystemId::default()),
            base_2: Cell::new(BaseId::default()),
            room: Cell::new(RoomId::default()),
            voice: Cell::new(0),
            rank: Cell::new(0),
            story: Cell::new(true),
            comm_costume: RefCell::new(Costume::default()),
            base_costume: RefCell::new(Costume::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<CharacterSetCharacterInfo>) {
        let id = other.id.borrow().clone();
        *self.id.borrow_mut() = id;
        self.is_restart.set(other.is_restart.get());
        self.is_auto_save.set(other.is_auto_save.get());
        self.in_use.set(other.in_use.get());
        let name = other.name.borrow().clone();
        *self.name.borrow_mut() = name;
        let description = other.description.borrow().clone();
        *self.description.borrow_mut() = description;
        self.description_ids.set(other.description_ids.get());
        self.file_time_low.set(other.file_time_low.get());
        self.file_time_high.set(other.file_time_high.get());
        self.ship_archetype.set(other.ship_archetype.get());
        self.money.set(other.money.get());
        self.hull_status.set(other.hull_status.get());
        self.equipment.copy_from(&other.equipment);
        self.collision_groups.borrow_mut().clear();
        let groups = other.collision_groups.borrow().clone();
        self.collision_groups.borrow_mut().extend(groups);
        self.system.set(other.system.get());
        self.base_2.set(other.base_2.get());
        self.room.set(other.room.get());
        self.voice.set(other.voice.get());
        self.rank.set(other.rank.get());
        self.story.set(other.story.get());
        let comm_costume = other.comm_costume.borrow().clone();
        *self.comm_costume.borrow_mut() = comm_costume;
        let base_costume = other.base_costume.borrow().clone();
        *self.base_costume.borrow_mut() = base_costume;
    }
}
