use crate::common::Archetype;
use crate::common::ArchetypeId;
use crate::common::CacheString;
use crate::common::SubObjectIds;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static EQUIPMENT_ITEM_CARGO_BAY_HARDPOINT_NAME: RefCell<CacheString> = RefCell::new(CacheString::new_text(Some("BAY")));
}

#[derive(Default)]
pub struct EquipmentItem {
    pub this: Weak<Self>,
    pub selected: Cell<bool>,
    pub id: Cell<u16>,
    pub archetype_id: Cell<ArchetypeId>,
    pub hardpoint: RefCell<CacheString>,
    pub equipped: Cell<bool>,
    pub status: Cell<f32>,
    pub count: Cell<i32>,
    pub temporary: Cell<bool>,
    pub owner: Cell<i32>,
}

impl EquipmentItem {
    pub fn with_cargo_bay_hardpoint_name<R>(f: impl FnOnce(&RefCell<CacheString>) -> R) -> R {
        EQUIPMENT_ITEM_CARGO_BAY_HARDPOINT_NAME.with(f)
    }
    fn cargo_bay_hardpoint_name() -> CacheString {
        Self::with_cargo_bay_hardpoint_name(|name| name.borrow().clone())
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            selected: Cell::new(false),
            id: Cell::new(SubObjectIds::NONE),
            archetype_id: Cell::new(ArchetypeId::default()),
            hardpoint: RefCell::new(Self::cargo_bay_hardpoint_name()),
            equipped: Cell::new(false),
            status: Cell::new(1.0),
            count: Cell::new(1),
            temporary: Cell::new(false),
            owner: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_archetype_id(&self) -> ArchetypeId {
        self.archetype_id.get()
    }
    pub fn get_count(&self) -> i32 {
        self.count.get()
    }
    pub fn get_hardpoint(&self) -> CacheString {
        self.hardpoint.borrow().clone()
    }
    pub fn get_id(&self) -> u16 {
        self.id.get()
    }
    pub fn get_owner(&self) -> i32 {
        self.owner.get()
    }
    pub fn get_status(&self) -> f32 {
        self.status.get()
    }
    pub fn is_equipped(&self) -> bool {
        self.equipped.get()
    }
    pub fn duplicate(&self) -> Rc<EquipmentItem> {
        let copy = EquipmentItem::new();
        copy.copy_from_item(self);
        copy
    }
    pub fn copy_from(&self, other: &Rc<EquipmentItem>) {
        self.copy_from_item(other);
    }
    fn copy_from_item(&self, other: &EquipmentItem) {
        self.selected.set(other.selected.get());
        self.id.set(other.id.get());
        self.archetype_id.set(other.archetype_id.get());
        let hardpoint = other.hardpoint.borrow().clone();
        *self.hardpoint.borrow_mut() = hardpoint;
        self.equipped.set(other.equipped.get());
        self.status.set(other.status.get());
        self.count.set(other.count.get());
        self.temporary.set(other.temporary.get());
        self.owner.set(other.owner.get());
    }
    pub fn set_hardpoint(&self, new_hardpoint: &CacheString) {
        let value = new_hardpoint.value();
        self.hardpoint.borrow_mut().set_value(value);
    }
    pub fn set_count(&self, new_count: i32) {
        self.count.set(new_count);
    }
    pub fn set_owner(&self, new_owner: i32) {
        self.owner.set(new_owner);
    }
    pub fn is_internal(&self) -> bool {
        self.hardpoint.borrow().value() == Self::cargo_bay_hardpoint_name().value()
    }
    pub fn make_internal(&self) {
        let value = Self::cargo_bay_hardpoint_name().value();
        self.hardpoint.borrow_mut().set_value(value);
    }
    pub fn get_cargo_space_occupied(&self) -> f32 {
        let mut space = 0.0;
        if self.is_internal()
            && self.archetype_id.get() != ArchetypeId::none()
            && let Some(archetype) = Archetype::get_equipment(self.archetype_id.get())
        {
            space = self.count.get() as f32 * archetype.archetype_equipment_base().volume.get();
        }
        space
    }
    pub fn next_of_archetype(
        items: &[Rc<EquipmentItem>],
        archetype_id: ArchetypeId,
        previous: Option<&Rc<EquipmentItem>>,
    ) -> Option<Rc<EquipmentItem>> {
        let mut previous = previous.cloned();
        for item in items {
            if item.get_archetype_id() == archetype_id {
                match &previous {
                    None => return Some(item.clone()),
                    Some(previous_item) => {
                        if Rc::ptr_eq(previous_item, item) {
                            previous = None;
                        }
                    }
                }
            }
        }
        None
    }
    pub fn add_to_list(
        equipment: &mut Vec<Rc<EquipmentItem>>,
        item: &Rc<EquipmentItem>,
        combine: bool,
    ) -> bool {
        if combine {
            let mut existing: Option<Rc<EquipmentItem>> = None;
            loop {
                existing = EquipmentItem::next_of_archetype(
                    equipment,
                    item.get_archetype_id(),
                    existing.as_ref(),
                );
                let Some(existing) = &existing else {
                    break;
                };
                if existing.temporary.get() == item.temporary.get()
                    && existing.get_owner() == item.get_owner()
                    && eq_ignore_case(
                        &existing.get_hardpoint().get_string(),
                        &item.get_hardpoint().get_string(),
                    )
                {
                    if existing.get_status() < 1.0 {
                        if item.get_status() < 1.0 {
                            let status = existing.get_status() + item.get_status();
                            let count = existing.get_count() + item.get_count();
                            if status < 1.0 {
                                existing.set_count(count - 1);
                                existing.status.set(status);
                            } else {
                                existing.set_count(count);
                                existing.status.set(status - 1.0);
                            }
                        } else {
                            existing.set_count(existing.get_count() + item.get_count());
                        }
                    } else {
                        existing.set_count(existing.get_count() + item.get_count());
                        existing.status.set(item.get_status());
                    }
                    return true;
                }
            }
        }
        equipment.push(EquipmentItem::duplicate(item));
        false
    }
}
