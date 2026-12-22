use crate::common::ArchetypeId;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemList;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EquipmentItemVector {
    pub this: Weak<Self>,
    pub equip: RefCell<Vec<Rc<EquipmentItem>>>,
}

impl EquipmentItemVector {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            equip: RefCell::new(Default::default()),
        })
    }
    pub fn new_list(list: &Rc<EquipmentItemList>) -> Rc<Self> {
        let vector = EquipmentItemVector::new();
        let items = list.equip.borrow().clone();
        vector.copy_items(&items);
        vector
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
    pub fn copy_from(&self, other: &Rc<EquipmentItemVector>) {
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
    pub fn append(&self, other: &Rc<EquipmentItemVector>) {
        let items = other.equip.borrow().clone();
        for item in &items {
            let copy = EquipmentItem::duplicate(item);
            self.equip.borrow_mut().push(copy);
        }
    }
    pub fn add_equipment_item(&self, item: &Rc<EquipmentItem>, combine: bool) -> bool {
        EquipmentItem::add_to_list(&mut self.equip.borrow_mut(), item, combine)
    }
    pub fn next_of_archetype(
        &self,
        archetype_id: ArchetypeId,
        previous: Option<&Rc<EquipmentItem>>,
    ) -> Option<Rc<EquipmentItem>> {
        EquipmentItem::next_of_archetype(&self.equip.borrow(), archetype_id, previous)
    }
}
