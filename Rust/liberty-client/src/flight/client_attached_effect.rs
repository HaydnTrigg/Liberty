use crate::common::ArchetypeClientAttachedEffect;
use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::CreateEffectFactory;
use crate::flight::EffectInstance;
use crate::flight::client_archetype_of_equipment;
use crate::flight::connect_client_equipment;
use crate::flight::notification_as;
use liberty_engine::mathematics::Transform;
use liberty_engine::scene::HardpointInfo;
use liberty_game::common::AttachedFxEquip;
use liberty_game::common::Equip;
use liberty_game::common::ExternalEquip;
use liberty_game::common::INotify;
use liberty_game::common::Ship;
use liberty_game::common::notifications::EquipDisconnectingNotification;
use liberty_game::common::notifications::Notification;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientAttachedEffect {
    pub this: Weak<Self>,
    pub base: ClientEquipBase,
    pub effect: Rc<EffectInstance>,
}

impl ClientAttachedEffect {
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        let client = connect_client_equipment(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientEquipBase::new(equipment.clone(), owner.clone()),
            effect: EffectInstance::new(),
        }));
        let particles = client.required_client_archetype().particles.get();
        if !particles.is_empty() {
            let effect_equipment = equipment
                .downcast::<AttachedFxEquip>()
                .expect("Specified cast is not valid.");
            let mut placement = HardpointInfo::default();
            if effect_equipment.get_hardpoint_info(&mut placement) {
                CreateEffectFactory::basic().create_owner_engine_instance(
                    particles,
                    Some(&owner.space_object_rc()),
                    effect_equipment.get_parent_connector(false).as_ref(),
                    Transform::new(placement.orientation, placement.point),
                    Some(&client.effect),
                );
            }
        }
        client
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_client_archetype(&self) -> Rc<ArchetypeClientAttachedEffect> {
        client_archetype_of_equipment(&self.required_equipment())
    }
}

impl ClientEquip for ClientAttachedEffect {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        self.effect.delete();
        crate::flight::client_equip_delete(self);
    }
    fn update(&self, delta_time: f32) -> bool {
        let equipment = self.base.equipment.borrow().clone();
        let effect = self.effect.effect.borrow().clone();
        if let Some(equipment) = equipment
            && !equipment.is_destroyed()
            && let Some(effect) = effect
            && self.required_client_archetype().use_throttle.get()
            && let Some(ship) = Ship::cast_game_object_2(
                self.base
                    .owner
                    .linked_space_object_base()
                    .link
                    .common_object()
                    .as_ref(),
            )
        {
            effect.set_strength(ship.get_throttle());
        }
        crate::flight::client_equip_update(self, delta_time)
    }
}

impl INotify for ClientAttachedEffect {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        if notification_as::<EquipDisconnectingNotification>(notification).is_some() {
            self.base
                .owner
                .client_game_object_base()
                .effects
                .remove(&self.effect);
        }

        crate::flight::client_equip_notify(self, notification);
    }
}
