use crate::common::ArchetypeId;
use crate::common::CacheString;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemVector;
use crate::common::GoodList;
use crate::common::ItemRemoval;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EquipmentItemList {
    pub this: Weak<Self>,
    pub equip: RefCell<Vec<Rc<EquipmentItem>>>,
}

impl EquipmentItemList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            equip: RefCell::new(Default::default()),
        })
    }
    pub fn new_source(source: &Rc<EquipmentItemVector>) -> Rc<Self> {
        let list = EquipmentItemList::new();
        let items = source.equip.borrow().clone();
        list.copy_items(&items);
        list
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {}
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn duplicate(&self) -> Rc<EquipmentItemList> {
        let copy = EquipmentItemList::new();
        let items = self.equip.borrow().clone();
        copy.copy_items(&items);
        copy
    }
    pub fn copy_from(&self, other: &Rc<EquipmentItemList>) {
        if std::ptr::eq(self, Rc::as_ptr(other)) {
            return;
        }
        let items = other.equip.borrow().clone();
        self.copy_items(&items);
    }
    pub fn copy_items(&self, items: &[Rc<EquipmentItem>]) {
        if std::ptr::eq(items.as_ptr(), self.equip.borrow().as_ptr()) {
            return;
        }
        let copies: Vec<Rc<EquipmentItem>> = items
            .iter()
            .map(|item| EquipmentItem::duplicate(item))
            .collect();
        let mut equip = self.equip.borrow_mut();
        equip.clear();
        equip.extend(copies);
    }
    pub fn add_equipment_item(&self, item: &Rc<EquipmentItem>, combine: bool) -> bool {
        EquipmentItem::add_to_list(&mut self.equip.borrow_mut(), item, combine)
    }
    pub fn remove_equipment_item(&self, id: u16, count: i32) -> ItemRemoval {
        let index = self
            .equip
            .borrow()
            .iter()
            .position(|item| item.get_id() == id);
        let Some(index) = index else {
            return ItemRemoval::NotFound;
        };

        let item = self.equip.borrow()[index].clone();
        if count == -1 {
            item.set_count(0);
        } else {
            item.set_count(item.get_count() - count);
            item.status.set(1.0);
        }

        if item.get_count() == 0 {
            self.equip.borrow_mut().remove(index);
            return ItemRemoval::Removed;
        }
        ItemRemoval::Reduced
    }
    pub fn find_equipment_item(&self, hardpoint: &CacheString) -> Option<Rc<EquipmentItem>> {
        let value = hardpoint.value();
        self.equip
            .borrow()
            .iter()
            .find(|item| item.hardpoint.borrow().value() == value)
            .cloned()
    }
    pub fn find_equipment_item_id(&self, id: u16) -> Option<Rc<EquipmentItem>> {
        self.equip
            .borrow()
            .iter()
            .find(|item| item.get_id() == id)
            .cloned()
    }
    pub fn next_of_archetype(
        &self,
        archetype_id: ArchetypeId,
        previous: Option<&Rc<EquipmentItem>>,
    ) -> Option<Rc<EquipmentItem>> {
        EquipmentItem::next_of_archetype(&self.equip.borrow(), archetype_id, previous)
    }
    pub fn find_matching_cargo(
        &self,
        archetype_id: ArchetypeId,
        count: i32,
        status: f32,
    ) -> Option<Rc<EquipmentItem>> {
        let mut found: Option<Rc<EquipmentItem>> = None;
        let mut item: Option<Rc<EquipmentItem>> = None;
        if GoodList::is_combinable(archetype_id) {
            loop {
                item = self.next_of_archetype(archetype_id, item.as_ref());
                let Some(current) = &item else {
                    break;
                };
                if !current.temporary.get() && current.get_count() >= count {
                    return Some(current.clone());
                }
            }
        } else {
            let mut best = 2.0;
            loop {
                item = self.next_of_archetype(archetype_id, item.as_ref());
                let Some(current) = &item else {
                    break;
                };
                if !current.temporary.get() && !current.is_equipped() {
                    let difference = status - current.get_status();
                    if difference < best {
                        best = difference;
                        found = Some(current.clone());
                    }
                }
            }
        }
        found
    }
    pub fn get_cargo_space_occupied(&self) -> f32 {
        let items = self.equip.borrow().clone();
        let mut space = 0.0;
        for item in &items {
            space += item.get_cargo_space_occupied();
        }
        space
    }
}
