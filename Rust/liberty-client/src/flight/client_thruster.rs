use crate::common::ArchetypeClientThruster;
use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::CreateEffectFactory;
use crate::flight::EffectInstance;
use crate::flight::client_archetype_of_equipment;
use crate::flight::connect_client_equipment;
use crate::flight::notification_as;
use crate::screens::Messaging;
use crate::screens::Player;
use liberty_engine::mathematics::Transform;
use liberty_engine::scene::HardpointInfo;
use liberty_game::common::AttachedEquip;
use liberty_game::common::Equip;
use liberty_game::common::Hierarchy;
use liberty_game::common::INotify;
use liberty_game::common::NicknameId;
use liberty_game::common::ThrusterEquip;
use liberty_game::common::notifications::EquipActivatedNotification;
use liberty_game::common::notifications::EquipDeactivatedNotification;
use liberty_game::common::notifications::EquipDisconnectingNotification;
use liberty_game::common::notifications::NotEnoughPowerNotification;
use liberty_game::common::notifications::Notification;
use liberty_platform::Log;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_THRUSTER_THRUSTER_DESTROYED: u32 = NicknameId::create(Some("thruster_destroyed"));
}

pub struct ClientThruster {
    pub this: Weak<Self>,
    pub base: ClientEquipBase,
    pub flame: Rc<EffectInstance>,
}

impl ClientThruster {
    pub fn thruster_destroyed() -> u32 {
        CLIENT_THRUSTER_THRUSTER_DESTROYED.with(|id| *id)
    }
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        let client = connect_client_equipment(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientEquipBase::new(equipment.clone(), owner.clone()),
            flame: EffectInstance::new(),
        }));
        let thruster = equipment
            .downcast::<ThrusterEquip>()
            .expect("Specified cast is not valid.");
        let client_archetype = client_archetype_of_equipment::<ArchetypeClientThruster>(equipment);
        let hardpoint_particles = client_archetype.hardpoint_particles.borrow().value();
        if !hardpoint_particles.is_empty() && !client_archetype.particles.get().is_empty() {
            let mut index = None;
            let mut placement = HardpointInfo::default();
            if Hierarchy::find_hardpoint_in_parent_space(
                thruster.get_root_instance().as_ref(),
                Some(&hardpoint_particles),
                &mut index,
                &mut placement,
            ) {
                CreateEffectFactory::basic().create_owner_engine_instance(
                    client_archetype.particles.get(),
                    Some(&owner.space_object_rc()),
                    index.as_ref(),
                    Transform::new(placement.orientation, placement.point),
                    Some(&client.flame),
                );
            } else {
                Log::warning(&format!(
                    "Thruster hardpoint not found: {hardpoint_particles}"
                ));
            }
        }
        client
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ClientEquip for ClientThruster {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        self.flame.delete();
        crate::flight::client_equip_delete(self);
    }
}

impl INotify for ClientThruster {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        let owner = &self.base.owner;
        let effect = self.flame.effect.borrow().clone();
        if notification_as::<EquipDisconnectingNotification>(notification).is_some() {
            if self.owner_is_living_player() {
                Messaging::say(Self::thruster_destroyed());
            }
            owner.client_game_object_base().effects.remove(&self.flame);
        } else if notification_as::<EquipActivatedNotification>(notification).is_some() {
            if let Some(effect) = effect {
                effect.set_strength(1.0);
            }
        } else if notification_as::<EquipDeactivatedNotification>(notification).is_some() {
            if let Some(effect) = effect {
                effect.set_strength(0.0);
            }
        } else if notification_as::<NotEnoughPowerNotification>(notification).is_some()
            && owner.owner_player() == Player::client_id()
        {
            owner.toggle_thrusters(false, Player::client_id());
        }

        crate::flight::client_equip_notify(self, notification);
    }
}
