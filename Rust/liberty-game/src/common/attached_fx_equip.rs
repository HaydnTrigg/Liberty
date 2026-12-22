use crate::common::ArchetypeAttachedFxEquip;
use crate::common::ArchetypeEquipment;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::ExternalEquip;
use crate::common::ExternalEquipBase;
use crate::common::UpdateLevel;
use crate::common::notifications::EquipDisconnectingNotification;
use crate::common::notifications::Notification;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct AttachedFxEquip {
    pub this: Weak<Self>,
    pub base: ExternalEquipBase,
}

impl AttachedFxEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeAttachedFxEquip>,
        temporary: bool,
    ) -> Rc<Self> {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base = ExternalEquipBase::new(EquipType::AttachedFx, owner, id, &equipment, temporary);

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
}

impl Equip for AttachedFxEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn is_destroyed(&self) -> bool {
        crate::common::external_equip_is_destroyed(self)
    }
    fn destruct(&self) {
        crate::common::external_equip_destroy(self);
        crate::common::external_equip_destruct(self);
    }
    fn notify_collision_group_destroyed(&self, group: u16) {
        let connector = self.external_equip_base().parent_connector.borrow().clone();
        if ExternalEquipBase::is_under_collision_group(
            &self.external_equip_rc(),
            &self.get_owner(),
            connector.as_ref(),
            group,
        ) {
            self.disconnect();
            let notification: Rc<dyn Notification> = EquipDisconnectingNotification::new();
            self.notify(&notification);
        }
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> bool {
        crate::common::external_equip_update(self, delta, level)
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::external_equip_get_equipment_item(self, item)
    }
    fn destroy(&self) {
        crate::common::external_equip_destroy(self)
    }
    fn get_connection_position_orientation(
        &self,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) {
        crate::common::external_equip_get_connection_position_orientation(
            self,
            position,
            orientation,
        )
    }
}

impl ExternalEquip for AttachedFxEquip {
    fn external_equip_base(&self) -> &ExternalEquipBase {
        &self.base
    }
    fn external_equip_rc(&self) -> Rc<dyn ExternalEquip> {
        self.rc()
    }
}
