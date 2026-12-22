use crate::common::ArchetypeClientRepairDroid;
use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::CreateEffectFactory;
use crate::flight::EffectInstance;
use crate::flight::Space;
use crate::flight::client_archetype_of_equipment;
use crate::flight::connect_client_equipment;
use crate::flight::notification_as;
use crate::flight::same_client_object;
use crate::screens::Messaging;
use liberty_engine::mathematics::Transform;
use liberty_game::common::Equip;
use liberty_game::common::INotify;
use liberty_game::common::NicknameId;
use liberty_game::common::notifications::EquipActivatedNotification;
use liberty_game::common::notifications::EquipDeactivatedNotification;
use liberty_game::common::notifications::Notification;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_REPAIR_DROID_REPAIR_DROID_ACTIVATED: u32 = NicknameId::create(Some("repair_droid_activated"));
    static CLIENT_REPAIR_DROID_REPAIR_DROID_DEACTIVATED: u32 = NicknameId::create(Some("repair_droid_deactivated"));
    static CLIENT_REPAIR_DROID_REPAIR_DROID_EXHAUSTED: u32 = NicknameId::create(Some("repair_droid_exhausted"));
}

pub struct ClientRepairDroid {
    pub this: Weak<Self>,
    pub base: ClientEquipBase,
    pub active_effect: Rc<EffectInstance>,
}

impl ClientRepairDroid {
    pub fn repair_droid_activated() -> u32 {
        CLIENT_REPAIR_DROID_REPAIR_DROID_ACTIVATED.with(|id| *id)
    }
    pub fn repair_droid_deactivated() -> u32 {
        CLIENT_REPAIR_DROID_REPAIR_DROID_DEACTIVATED.with(|id| *id)
    }
    pub fn repair_droid_exhausted() -> u32 {
        CLIENT_REPAIR_DROID_REPAIR_DROID_EXHAUSTED.with(|id| *id)
    }
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        connect_client_equipment(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientEquipBase::new(equipment.clone(), owner.clone()),
            active_effect: EffectInstance::new(),
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_client_archetype(&self) -> Rc<ArchetypeClientRepairDroid> {
        client_archetype_of_equipment(&self.required_equipment())
    }
}

impl ClientEquip for ClientRepairDroid {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        self.active_effect.delete();
        crate::flight::client_equip_delete(self);
    }
}

impl INotify for ClientRepairDroid {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        let owner = &self.base.owner;
        if notification_as::<EquipDeactivatedNotification>(notification).is_some() {
            owner
                .client_game_object_base()
                .effects
                .remove(&self.active_effect);
            if same_client_object(Space::get_player().as_ref(), Some(owner)) && !owner.is_vanished()
            {
                Messaging::say(if self.required_equipment().get_hit_points() > 0.0 {
                    Self::repair_droid_deactivated()
                } else {
                    Self::repair_droid_exhausted()
                });
            }
        } else if notification_as::<EquipActivatedNotification>(notification).is_some() {
            self.active_effect.stop();
            CreateEffectFactory::basic().create_owner_engine_instance(
                self.required_client_archetype().active_effect.get(),
                Some(&owner.space_object_rc()),
                owner.get_instance().as_ref(),
                Transform::identity(),
                Some(&self.active_effect),
            );
            if same_client_object(Space::get_player().as_ref(), Some(owner)) && !owner.is_vanished()
            {
                Messaging::say(Self::repair_droid_activated());
            }
        }

        crate::flight::client_equip_notify(self, notification);
    }
}
