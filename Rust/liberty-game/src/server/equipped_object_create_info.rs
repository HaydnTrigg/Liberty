use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CollisionGroupState;
use crate::common::Costume;
use crate::common::EquipmentItemVector;
use crate::common::ObjectId;
use crate::common::ShieldState;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct EquippedObjectCreateInfoBase {
    pub id: Cell<ObjectId>,
    pub archetype_id: Cell<ArchetypeId>,
    pub base_2: Cell<BaseId>,
    pub vibe: Cell<i32>,
    pub costume: RefCell<Costume>,
    pub voice_id: Cell<u32>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Quaternion>,
    pub hit_points: Cell<i32>,
    pub shield: Cell<Option<ShieldState>>,
    pub loadout: Cell<u32>,
    pub equipment: Rc<EquipmentItemVector>,
    pub collision_groups: RefCell<Vec<CollisionGroupState>>,
    pub flagged: Cell<bool>,
}

impl EquippedObjectCreateInfoBase {
    pub fn new() -> Self {
        Self {
            id: Cell::new(ObjectId::default()),
            archetype_id: Cell::new(ArchetypeId::default()),
            base_2: Cell::new(BaseId::default()),
            vibe: Cell::new(-1),
            costume: RefCell::new(Costume::default()),
            voice_id: Cell::new(0),
            position: Cell::new(Vector::default()),
            orientation: Cell::new(Quaternion::default()),
            hit_points: Cell::new(-1),
            shield: Cell::new(None),
            loadout: Cell::new(0),
            equipment: EquipmentItemVector::new(),
            collision_groups: RefCell::new(Vec::new()),
            flagged: Cell::new(false),
        }
    }
}

impl Default for EquippedObjectCreateInfoBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait EquippedObjectCreateInfo: Any {
    fn equipped_object_create_info_base(&self) -> &EquippedObjectCreateInfoBase;
    fn equipped_object_create_info_rc(&self) -> Rc<dyn EquippedObjectCreateInfo>;
    fn clear(&self) {
        equipped_object_create_info_clear(self)
    }
}

pub fn equipped_object_create_info_clear<This: EquippedObjectCreateInfo + ?Sized>(this: &This) {
    let base = this.equipped_object_create_info_base();
    base.id.set(ObjectId::none());
    base.archetype_id.set(ArchetypeId::none());
    base.base_2.set(BaseId::none());
    base.vibe.set(-1);
    base.voice_id.set(0);
    base.loadout.set(0);
    base.flagged.set(false);
    base.equipment.equip.borrow_mut().clear();
    base.collision_groups.borrow_mut().clear();
}
