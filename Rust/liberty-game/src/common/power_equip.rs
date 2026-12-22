use crate::common::ArchetypeEquipment;
use crate::common::ArchetypePower;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::GameObject;
use crate::common::InternalEquip;
use crate::common::InternalEquipBase;
use crate::common::Ship;
use crate::common::UpdateLevel;
use crate::common::equip_activate;
use crate::common::equip_destroy;
use crate::common::equip_update;
use crate::common::equipment_archetype_as;
use crate::common::internal_equip_destruct;
use std::rc::Rc;
use std::rc::Weak;

pub struct PowerEquip {
    pub this: Weak<Self>,
    pub base: InternalEquipBase,
}

impl PowerEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypePower>,
        temporary: bool,
    ) -> Rc<Self> {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base = InternalEquipBase::new(EquipType::Power, owner, id, &equipment, temporary);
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
    pub fn get_charge_rate(&self) -> f32 {
        if self.is_destroyed() {
            0.0
        } else {
            self.power_archetype().charge_rate.get()
        }
    }
    pub fn get_capacity(&self) -> f32 {
        if self.is_destroyed() {
            0.0
        } else {
            self.power_archetype().capacity.get()
        }
    }
    pub fn get_thrust_charge_rate(&self) -> f32 {
        if self.is_destroyed() {
            0.0
        } else {
            self.power_archetype().thrust_charge_rate.get()
        }
    }
    pub fn power_archetype(&self) -> Rc<ArchetypePower> {
        equipment_archetype_as::<ArchetypePower>(&self.equip_base().archetype)
    }
}

impl Equip for PowerEquip {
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
    fn update(&self, delta: f32, level: UpdateLevel) -> bool {
        if self.is_functioning() {
            let owner = self.get_owner();
            let base = owner.equipped_object_base();
            let power = self.get_charge_rate() * delta + base.power.get();
            base.power.set(if power < base.max_power.get() {
                power
            } else {
                base.max_power.get()
            });
            let object: Rc<dyn GameObject> = owner.clone();
            if let Some(ship) = object.downcast::<Ship>() {
                let thrust = self.get_thrust_charge_rate() * delta + ship.thrust_power.get();
                ship.thrust_power
                    .set(if thrust < ship.max_thrust_power.get() {
                        thrust
                    } else {
                        ship.max_thrust_power.get()
                    });
            }
        }
        equip_update(self, delta, level)
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::internal_equip_get_equipment_item(self, item)
    }
}

impl InternalEquip for PowerEquip {
    fn internal_equip_base(&self) -> &InternalEquipBase {
        &self.base
    }
    fn internal_equip_rc(&self) -> Rc<dyn InternalEquip> {
        self.rc()
    }
}
