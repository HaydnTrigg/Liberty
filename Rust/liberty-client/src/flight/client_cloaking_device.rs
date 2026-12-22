use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::CreateEffectFactory;
use crate::flight::InstanceAppearance;
use crate::flight::connect_client_equipment;
use crate::flight::notification_as;
use liberty_engine::mathematics::Transform;
use liberty_game::common::AttachedEquip;
use liberty_game::common::CloakingDeviceEquip;
use liberty_game::common::Equip;
use liberty_game::common::INotify;
use liberty_game::common::notifications::EquipActivatedNotification;
use liberty_game::common::notifications::EquipDeactivatedNotification;
use liberty_game::common::notifications::Notification;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientCloakingDevice {
    pub this: Weak<Self>,
    pub base: ClientEquipBase,
}

impl ClientCloakingDevice {
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        connect_client_equipment(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientEquipBase::new(equipment.clone(), owner.clone()),
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn required_cloak(&self) -> Rc<CloakingDeviceEquip> {
        self.required_equipment()
            .downcast::<CloakingDeviceEquip>()
            .expect("Specified cast is not valid.")
    }
}

impl ClientEquip for ClientCloakingDevice {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        InstanceAppearance::restore(self.base.owner.get_instance().as_ref());
        crate::flight::client_equip_delete(self);
    }
}

impl INotify for ClientCloakingDevice {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        let owner = &self.base.owner;
        if notification_as::<EquipDeactivatedNotification>(notification).is_some() {
            InstanceAppearance::restore(owner.get_instance().as_ref());
            CreateEffectFactory::basic().create(
                self.required_cloak()
                    .cloaking_device_archetype()
                    .cloakin_fx
                    .get(),
                owner.get_transform(),
                owner.get_velocity(),
                None,
            );
        } else if notification_as::<EquipActivatedNotification>(notification).is_some() {
            CreateEffectFactory::basic().create_owner_engine_instance(
                self.required_cloak()
                    .cloaking_device_archetype()
                    .cloakout_fx
                    .get(),
                Some(&owner.space_object_rc()),
                self.required_cloak().get_root_instance().as_ref(),
                Transform::identity(),
                None,
            );
        }

        crate::flight::client_equip_notify(self, notification);
    }
}
