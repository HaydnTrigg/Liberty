use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeTradeLaneEquip;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::InternalEquip;
use crate::common::InternalEquipBase;
use crate::common::equip_destroy;
use crate::common::internal_equip_destruct;
use std::rc::Rc;
use std::rc::Weak;

pub struct TradeLaneEquip {
    pub this: Weak<Self>,
    pub base: InternalEquipBase,
}

impl TradeLaneEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeTradeLaneEquip>,
        temporary: bool,
    ) -> Rc<Self> {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base =
            InternalEquipBase::new(EquipType::TradeLaneEquip, owner, id, &equipment, temporary);

        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn cast(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<TradeLaneEquip>> {
        if let Some(equip) = equip.filter(|equip| equip.get_type() == EquipType::TradeLaneEquip) {
            return Some(
                equip
                    .downcast::<TradeLaneEquip>()
                    .expect("The equipment is not trade lane equipment."),
            );
        }
        None
    }
}

impl Equip for TradeLaneEquip {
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

impl InternalEquip for TradeLaneEquip {
    fn internal_equip_base(&self) -> &InternalEquipBase {
        &self.base
    }
    fn internal_equip_rc(&self) -> Rc<dyn InternalEquip> {
        self.rc()
    }
}
