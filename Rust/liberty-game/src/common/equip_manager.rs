use crate::LinkedList;
use crate::LinkedListNode;
use crate::common::CacheString;
use crate::common::CargoEquip;
use crate::common::Equip;
use crate::common::EquipType;
use crate::common::EquippedObject;
use crate::common::ExternalEquip;
use crate::common::SubObjectIds;
use liberty_engine::scene::EngineInstance;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EquipManager {
    pub this: Weak<Self>,
    pub owner: RefCell<Option<Weak<dyn EquippedObject>>>,
    pub main_equipment: LinkedList<Option<Rc<dyn Equip>>>,
    pub passive_equipment: LinkedList<Option<Rc<dyn Equip>>>,
    pub decaying_cargo: Cell<i32>,
}

impl EquipManager {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner: RefCell::new(None),
            main_equipment: Default::default(),
            passive_equipment: Default::default(),
            decaying_cargo: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn size(&self) -> i32 {
        self.passive_equipment.count() + self.main_equipment.count()
    }
    pub fn has_decaying_cargo(&self) -> bool {
        self.decaying_cargo.get() > 0
    }
    pub fn destruct(&self) {
        self.clear();
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn initialize(&self, owner: Option<Rc<dyn EquippedObject>>) {
        let unset = self.owner.borrow().is_none();
        if unset {
            *self.owner.borrow_mut() = owner.as_ref().map(Rc::downgrade);
        }
    }
    pub fn add_new_equipment(&self, equipment: &Rc<dyn Equip>) {
        if (equipment.get_type() & EquipType::Passive).bits() != 0 {
            self.passive_equipment.add_last(Some(equipment.clone()));
        } else {
            self.main_equipment.add_last(Some(equipment.clone()));
        }
        if Self::is_decaying_cargo(equipment) {
            self.decaying_cargo
                .set(self.decaying_cargo.get().wrapping_add(1));
        }
    }
    pub fn clear(&self) {
        Self::clear_list(&self.passive_equipment);
        Self::clear_list(&self.main_equipment);
        self.decaying_cargo.set(0);
    }
    fn clear_list(list: &LinkedList<Option<Rc<dyn Equip>>>) {
        let mut node = list.first();
        while let Some(current) = node {
            let equipment = current.value();
            current.set_value(None);
            if let Some(equipment) = equipment {
                equipment.delete();
            }
            node = current.next();
        }
        list.clear();
    }
    pub fn clean_up(&self) {
        self.clean_up_list(&self.passive_equipment);
        self.clean_up_list(&self.main_equipment);
    }
    fn clean_up_list(&self, list: &LinkedList<Option<Rc<dyn Equip>>>) {
        let mut node = list.first();
        while let Some(current) = node {
            let next = current.next();
            let equipment = Self::require_equip(&current);
            if equipment.can_delete() {
                if Self::is_decaying_cargo(&equipment) {
                    self.decaying_cargo
                        .set(self.decaying_cargo.get().wrapping_sub(1));
                }
                list.remove_node(&current);
                equipment.delete();
            }
            node = next;
        }
    }
    pub fn instance_to_sub_object_id(&self, instance: Option<&Rc<EngineInstance>>) -> u16 {
        if instance.is_none() {
            return SubObjectIds::NONE;
        }
        for equipment in self.equipment(EquipType::Attached, false) {
            let equipment = equipment
                .as_attached_equip()
                .expect("The equipment is not attached equipment.");
            if equipment.is_instance_on_equipment(instance) {
                return equipment.get_id();
            }
        }
        SubObjectIds::NONE
    }
    pub fn equipment(&self, types: EquipType, include_destroyed: bool) -> EquipManagerWalk {
        EquipManagerWalk::new(self.rc(), types, include_destroyed)
    }
    pub fn find_by_hardpoint(&self, hardpoint: &CacheString) -> Option<Rc<dyn ExternalEquip>> {
        for equipment in self.equipment(EquipType::External, false) {
            let equipment = equipment
                .as_external_equip()
                .expect("The equipment is not external equipment.");
            if eq_ignore_case(
                &equipment.get_parent_hardpoint_name().get_string(),
                &hardpoint.get_string(),
            ) {
                return Some(equipment);
            }
        }
        None
    }
    pub fn require_by_id(&self, id: u16) -> Rc<dyn Equip> {
        self.find_by_id(id)
            .expect("There is no equipment with the sub-object id.")
    }
    pub fn find_by_id(&self, id: u16) -> Option<Rc<dyn Equip>> {
        let mut node = self.main_equipment.first();
        while let Some(current) = node {
            let equipment = Self::require_equip(&current);
            if equipment.get_id() == id {
                return Some(equipment);
            }
            node = current.next();
        }
        let mut node = self.passive_equipment.first();
        while let Some(current) = node {
            let equipment = Self::require_equip(&current);
            if equipment.get_id() == id {
                return Some(equipment);
            }
            node = current.next();
        }
        None
    }
    pub fn find_first(&self, types: EquipType) -> Option<Rc<dyn Equip>> {
        let mut walk = self.equipment(types, false);
        if walk.move_next() {
            Some(walk.current())
        } else {
            None
        }
    }
    fn require_equip(node: &EquipNode) -> Rc<dyn Equip> {
        node.value().expect("The list node holds no equipment.")
    }
    pub fn is_decaying_cargo(equipment: &Rc<dyn Equip>) -> bool {
        equipment.get_type() == EquipType::Cargo
            && equipment
                .downcast::<CargoEquip>()
                .expect("The equipment is not cargo.")
                .get_decay_damage_per_second()
                != 0.0
    }
}

type EquipNode = Rc<LinkedListNode<Option<Rc<dyn Equip>>>>;

#[derive(Clone)]
pub struct EquipManagerWalk {
    manager: Rc<EquipManager>,
    types: EquipType,
    include_destroyed: bool,
    node: Option<EquipNode>,
    passive: bool,
    started: bool,
    current: Option<Rc<dyn Equip>>,
}

impl EquipManagerWalk {
    pub fn new(manager: Rc<EquipManager>, types: EquipType, include_destroyed: bool) -> Self {
        Self {
            manager,
            types,
            include_destroyed,
            node: None,
            passive: false,
            started: false,
            current: None,
        }
    }
    pub fn current(&self) -> Rc<dyn Equip> {
        self.current
            .clone()
            .expect("The walk has no current equipment.")
    }
    pub fn set_current(&mut self, value: Rc<dyn Equip>) {
        self.current = Some(value);
    }
    pub fn get_enumerator(&self) -> EquipManagerWalk {
        self.clone()
    }
    pub fn move_next(&mut self) -> bool {
        loop {
            if !self.started {
                self.started = true;
                self.node = if (self.types & !EquipType::Passive).bits() != 0 {
                    self.manager.main_equipment.first()
                } else {
                    None
                };
            } else {
                self.node = self.node.as_ref().and_then(|node| node.next());
            }
            if self.node.is_none() {
                if self.passive || (self.types & EquipType::Passive).bits() == 0 {
                    return false;
                }
                let Some(first) = self.manager.passive_equipment.first() else {
                    return false;
                };
                self.passive = true;
                self.node = Some(first);
            }
            let node = self.node.as_ref().expect("The walk has a node.");
            if let Some(equipment) = node.value()
                && (self.types & equipment.get_type()).bits() != 0
                && (self.include_destroyed || !equipment.is_destroyed())
            {
                self.current = Some(equipment);
                return true;
            }
        }
    }
}

impl Iterator for EquipManagerWalk {
    type Item = Rc<dyn Equip>;

    fn next(&mut self) -> Option<Rc<dyn Equip>> {
        if self.move_next() {
            self.current.clone()
        } else {
            None
        }
    }
}
