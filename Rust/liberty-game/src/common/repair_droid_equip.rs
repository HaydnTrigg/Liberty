use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeRepairDroid;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::InternalEquip;
use crate::common::InternalEquipBase;
use crate::common::equip_destroy;
use crate::common::equipment_archetype_as;
use crate::common::internal_equip_destruct;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RepairDroidEquip {
    pub this: Weak<Self>,
    pub base: InternalEquipBase,
    pub hit_points: Cell<f32>,
}

impl RepairDroidEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeRepairDroid>,
        temporary: bool,
    ) -> Rc<Self> {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base = InternalEquipBase::new(EquipType::RepairDroid, owner, id, &equipment, temporary);

        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            hit_points: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn repair_droid_archetype(&self) -> Rc<ArchetypeRepairDroid> {
        equipment_archetype_as::<ArchetypeRepairDroid>(&self.equip_base().archetype)
    }
}

impl Equip for RepairDroidEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn destruct(&self) {
        equip_destroy(self);
        internal_equip_destruct(self);
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::internal_equip_get_equipment_item(self, item)
    }
    fn get_hit_points(&self) -> f32 {
        self.hit_points.get()
    }
    fn set_hit_points(&self, hit_points: f32) {
        self.hit_points.set(hit_points);
        if hit_points <= 0.0 {
            self.activate(false);
        }
    }
}

impl InternalEquip for RepairDroidEquip {
    fn internal_equip_base(&self) -> &InternalEquipBase {
        &self.base
    }
    fn internal_equip_rc(&self) -> Rc<dyn InternalEquip> {
        self.rc()
    }
}
