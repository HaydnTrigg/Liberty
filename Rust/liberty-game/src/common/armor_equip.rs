use crate::common::ArchetypeArmor;
use crate::common::ArchetypeEquipment;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::InternalEquip;
use crate::common::InternalEquipBase;
use crate::common::equip_activate;
use crate::common::equip_destroy;
use crate::common::equipment_archetype_as;
use crate::common::internal_equip_destruct;
use std::rc::Rc;
use std::rc::Weak;

pub struct ArmorEquip {
    pub this: Weak<Self>,
    pub base: InternalEquipBase,
}

impl ArmorEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeArmor>,
        temporary: bool,
    ) -> Rc<Self> {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base = InternalEquipBase::new(EquipType::Armor, owner, id, &equipment, temporary);
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        });
        equip_activate(&*value, true);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn armor_archetype(&self) -> Rc<ArchetypeArmor> {
        equipment_archetype_as::<ArchetypeArmor>(&self.equip_base().archetype)
    }
}

impl Equip for ArmorEquip {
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
}

impl InternalEquip for ArmorEquip {
    fn internal_equip_base(&self) -> &InternalEquipBase {
        &self.base
    }
    fn internal_equip_rc(&self) -> Rc<dyn InternalEquip> {
        self.rc()
    }
}
