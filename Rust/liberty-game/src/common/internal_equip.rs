use crate::common::ArchetypeEquipment;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::equip_destruct;
use crate::common::equip_get_equipment_item;
use std::rc::Rc;

pub struct InternalEquipBase {
    pub base: EquipBase,
}

impl InternalEquipBase {
    pub fn new(
        r#type: EquipType,
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<dyn ArchetypeEquipment>,
        temporary: bool,
    ) -> Self {
        Self {
            base: EquipBase::new(r#type, owner.clone(), id, archetype.clone(), temporary),
        }
    }
}

pub trait InternalEquip: Equip {
    fn internal_equip_base(&self) -> &InternalEquipBase;
    fn internal_equip_rc(&self) -> Rc<dyn InternalEquip>;
}

pub fn internal_equip_destruct<This: InternalEquip + ?Sized>(this: &This) {
    equip_destruct(this);
}

pub fn internal_equip_get_equipment_item<This: InternalEquip + ?Sized>(
    this: &This,
    item: &Rc<EquipmentItem>,
) -> bool {
    let result = equip_get_equipment_item(this, item);
    item.make_internal();
    result
}
