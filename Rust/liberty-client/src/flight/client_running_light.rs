use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::EffectInstance;
use crate::flight::FlashLight;
use crate::flight::Space;
use crate::flight::client_archetype_of_equipment;
use crate::flight::connect_client_equipment;
use crate::flight::effect::Effect;
use crate::flight::notification_as;
use crate::flight::same_client_object;
use liberty_engine::mathematics::Transform;
use liberty_engine::scene::HardpointInfo;
use liberty_game::common::Equip;
use liberty_game::common::ExternalEquip;
use liberty_game::common::INotify;
use liberty_game::common::LightEquip;
use liberty_game::common::notifications::EquipActivatedNotification;
use liberty_game::common::notifications::EquipDeactivatedNotification;
use liberty_game::common::notifications::EquipDisconnectingNotification;
use liberty_game::common::notifications::Notification;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientRunningLight {
    pub this: Weak<Self>,
    pub base: ClientEquipBase,
    pub light: Rc<EffectInstance>,
}

impl ClientRunningLight {
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        let client = connect_client_equipment(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientEquipBase::new(equipment.clone(), owner.clone()),
            light: EffectInstance::new(),
        }));
        if equipment.is_active() {
            client.create_light();
        }
        client
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn create_light(&self) {
        let light_equipment = self
            .required_equipment()
            .downcast::<LightEquip>()
            .expect("Specified cast is not valid.");
        let owner = &self.base.owner;
        let flash = FlashLight::new(same_client_object(
            Some(owner),
            Space::get_player().as_ref(),
        ));
        let mut placement = HardpointInfo::default();
        if light_equipment.get_hardpoint_info(&mut placement) {
            flash.attach(
                Some(&owner.space_object_rc()),
                light_equipment.get_parent_connector(false).as_ref(),
                Transform::new(placement.orientation, placement.point),
            );
            if flash.init(client_archetype_of_equipment(&light_equipment.equip_rc())) {
                let temporary = EffectInstance::new_effect(Some(flash.clone()));
                self.light.copy_from(&temporary);
                temporary.delete();
                owner.client_game_object_base().effects.add(&self.light);
            }
        }
        flash.release();
    }
}

impl ClientEquip for ClientRunningLight {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        self.light.delete();
        crate::flight::client_equip_delete(self);
    }
}

impl INotify for ClientRunningLight {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        let effects = &self.base.owner.client_game_object_base().effects;
        if notification_as::<EquipDeactivatedNotification>(notification).is_some() {
            if self.light.alive() {
                effects.remove(&self.light);
            }
        } else if notification_as::<EquipActivatedNotification>(notification).is_some() {
            if !self.light.alive() {
                self.create_light();
            }
        } else if notification_as::<EquipDisconnectingNotification>(notification).is_some() {
            effects.remove(&self.light);
        }

        crate::flight::client_equip_notify(self, notification);
    }
}
