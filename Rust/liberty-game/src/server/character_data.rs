use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CollisionGroupState;
use crate::common::Costume;
use crate::common::EquipmentItemList;
use crate::common::FormattedText;
use crate::common::IdString;
use crate::common::ReputationGroupId;
use crate::common::ReputationRelation;
use crate::common::RoomId;
use crate::common::StringId;
use crate::common::SubObjectIdsEquipmentIdMaker;
use crate::common::SystemId;
use crate::common::VisitState;
use crate::server::InterfaceState;
use glam::{Mat3, Vec3};
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

pub struct CharacterData {
    pub this: Weak<Self>,
    pub file_name: RefCell<String>,
    pub name: RefCell<String>,
    pub description: RefCell<String>,
    pub description_string_id: Cell<StringId>,
    pub time_stamp: Cell<u64>,
    pub ship_archetype: Cell<ArchetypeId>,
    pub money: Cell<i32>,
    pub hull_status: Cell<f32>,
    pub equipment: Rc<EquipmentItemList>,
    pub collision_groups: RefCell<Vec<CollisionGroupState>>,
    pub base_hull_status: Cell<f32>,
    pub base_equipment: Rc<EquipmentItemList>,
    pub base_collision_groups: RefCell<Vec<CollisionGroupState>>,
    pub base_2: Cell<BaseId>,
    pub last_base: Cell<BaseId>,
    pub room: Cell<RoomId>,
    pub system: Cell<SystemId>,
    pub position: Cell<Vec3>,
    pub orientation: Cell<Mat3>,
    pub starting_ring: Cell<IdString>,
    pub rank: Cell<i32>,
    pub story: Cell<bool>,
    pub relations: RefCell<Vec<ReputationRelation>>,
    pub affiliation: Cell<ReputationGroupId>,
    pub comm_costume: RefCell<Costume>,
    pub voice: RefCell<String>,
    pub base_costume: RefCell<Costume>,
    pub equipment_id_maker: Rc<SubObjectIdsEquipmentIdMaker>,
    pub weapon_groups: RefCell<String>,
    pub mission_log: RefCell<Vec<Rc<FormattedText>>>,
    pub interface_state: Cell<InterfaceState>,
    pub visits: RefCell<BTreeMap<u32, VisitState>>,
}

impl CharacterData {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            file_name: RefCell::new(String::new()),
            name: RefCell::new(String::new()),
            description: RefCell::new(String::new()),
            description_string_id: Cell::new(StringId::default()),
            time_stamp: Cell::new(0),
            ship_archetype: Cell::new(ArchetypeId::default()),
            money: Cell::new(0),
            hull_status: Cell::new(1.0),
            equipment: EquipmentItemList::new(),
            collision_groups: RefCell::new(Vec::new()),
            base_hull_status: Cell::new(1.0),
            base_equipment: EquipmentItemList::new(),
            base_collision_groups: RefCell::new(Vec::new()),
            base_2: Cell::new(BaseId::default()),
            last_base: Cell::new(BaseId::default()),
            room: Cell::new(RoomId::default()),
            system: Cell::new(SystemId::default()),
            position: Cell::new(Vec3::default()),
            orientation: Cell::new(Mat3::IDENTITY),
            starting_ring: Cell::new(IdString::new()),
            rank: Cell::new(0),
            story: Cell::new(true),
            relations: RefCell::new(Vec::new()),
            affiliation: Cell::new(ReputationGroupId::none()),
            comm_costume: RefCell::new(Costume::default()),
            voice: RefCell::new(String::new()),
            base_costume: RefCell::new(Costume::default()),
            equipment_id_maker: SubObjectIdsEquipmentIdMaker::new(),
            weapon_groups: RefCell::new(String::new()),
            mission_log: RefCell::new(Vec::new()),
            interface_state: Cell::new(InterfaceState::default()),
            visits: RefCell::new(BTreeMap::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<CharacterData>) {
        let same = std::ptr::eq(self, &**other);
        let text = other.file_name.borrow().clone();
        *self.file_name.borrow_mut() = text;
        let text = other.name.borrow().clone();
        *self.name.borrow_mut() = text;
        let text = other.description.borrow().clone();
        *self.description.borrow_mut() = text;
        self.description_string_id
            .set(other.description_string_id.get());
        self.time_stamp.set(other.time_stamp.get());
        self.ship_archetype.set(other.ship_archetype.get());
        self.money.set(other.money.get());
        self.hull_status.set(other.hull_status.get());
        self.equipment.copy_from(&other.equipment);
        self.collision_groups.borrow_mut().clear();
        let groups = other.collision_groups.borrow().clone();
        self.collision_groups.borrow_mut().extend(groups);
        self.base_hull_status.set(other.base_hull_status.get());
        self.base_equipment.copy_from(&other.base_equipment);
        self.base_collision_groups.borrow_mut().clear();
        let groups = other.base_collision_groups.borrow().clone();
        self.base_collision_groups.borrow_mut().extend(groups);
        self.base_2.set(other.base_2.get());
        self.last_base.set(other.last_base.get());
        self.room.set(other.room.get());
        self.system.set(other.system.get());
        self.position.set(other.position.get());
        self.orientation.set(other.orientation.get());
        self.starting_ring.set(other.starting_ring.get());
        self.rank.set(other.rank.get());
        self.story.set(other.story.get());
        self.relations.borrow_mut().clear();
        let relations = other.relations.borrow().clone();
        self.relations.borrow_mut().extend(relations);
        self.affiliation.set(other.affiliation.get());
        let costume = other.comm_costume.borrow().clone();
        *self.comm_costume.borrow_mut() = costume;
        let text = other.voice.borrow().clone();
        *self.voice.borrow_mut() = text;
        let costume = other.base_costume.borrow().clone();
        *self.base_costume.borrow_mut() = costume;
        self.equipment_id_maker.copy_from(&other.equipment_id_maker);
        let text = other.weapon_groups.borrow().clone();
        *self.weapon_groups.borrow_mut() = text;
        if !same {
            Self::copy_formatted_text_list(
                &mut self.mission_log.borrow_mut(),
                &mut other.mission_log.borrow_mut(),
            );
        }
        self.interface_state.set(other.interface_state.get());
        if !same {
            Self::copy_visits(
                &mut self.visits.borrow_mut(),
                &mut other.visits.borrow_mut(),
            );
        }
    }
    pub fn copy_formatted_text_list(
        destination: &mut Vec<Rc<FormattedText>>,
        source: &mut [Rc<FormattedText>],
    ) {
        destination.clear();
        for text in source.iter() {
            destination.push(FormattedText::duplicate(text));
        }
    }
    pub fn copy_visits(
        destination: &mut BTreeMap<u32, VisitState>,
        source: &mut BTreeMap<u32, VisitState>,
    ) {
        destination.clear();
        for (&id, &visit) in source.iter() {
            destination.insert(id, visit);
        }
    }
}
