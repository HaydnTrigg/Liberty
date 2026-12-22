use crate::common::ArchetypeId;
use crate::common::CacheString;
use crate::common::EquipmentItem;
use crate::network::PacketBase;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PacketEquipItem {
    pub this: Weak<Self>,
    pub archetype_id: Cell<ArchetypeId>,
    pub count: Cell<i32>,
    pub status: Cell<f32>,
    pub sub_object_id: Cell<u16>,
    pub equipped: Cell<bool>,
    pub temporary: Cell<bool>,
    pub hardpoint: RefCell<Option<String>>,
}

impl PacketEquipItem {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            archetype_id: Cell::new(ArchetypeId::none()),
            count: Cell::new(0),
            status: Cell::new(0.0),
            sub_object_id: Cell::new(0),
            equipped: Cell::new(false),
            temporary: Cell::new(false),
            hardpoint: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_hardpoint(item: &Rc<PacketEquipItem>, hardpoint: &str) {
        *item.hardpoint.borrow_mut() = Some(PacketBase::ansi_text(hardpoint));
    }
    pub fn from_equipment_item(description: &Rc<EquipmentItem>) -> Rc<PacketEquipItem> {
        let item = PacketEquipItem::new();

        item.archetype_id.set(description.get_archetype_id());
        item.count.set(description.get_count());
        item.status.set(description.get_status());
        item.sub_object_id.set(description.get_id());
        item.equipped.set(description.is_equipped());
        if !description.is_internal() {
            Self::set_hardpoint(&item, &description.get_hardpoint().value());
        }
        item
    }
    pub fn to_equipment_item(description: &Rc<EquipmentItem>, item: &Rc<PacketEquipItem>) {
        description.archetype_id.set(item.archetype_id.get());
        description.set_count(item.count.get());
        description.status.set(item.status.get());
        description.id.set(item.sub_object_id.get());
        description.equipped.set(item.equipped.get());
        let hardpoint = item.hardpoint.borrow().clone();
        if let Some(hardpoint) = hardpoint {
            description.set_hardpoint(&CacheString::new_text(Some(&hardpoint)));
        } else {
            description.make_internal();
        }
    }
}
