use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::ArchetypeClientTractor;
use crate::common::EffectArchetype;
use crate::common::PlayOptions;
use crate::common::Sound;
use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::CreateEffectFactory;
use crate::flight::EffectInstance;
use crate::flight::Space;
use crate::flight::TractorEffect;
use crate::flight::client_archetype_of_equipment;
use crate::flight::connect_client_equipment;
use crate::flight::effect::Effect;
use crate::flight::notification_as;
use crate::flight::same_client_object;
use crate::screens::Messaging;
use liberty_engine::mathematics::Transform;
use liberty_game::common::Equip;
use liberty_game::common::GameMode;
use liberty_game::common::INotify;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::TractorEquip;
use liberty_game::common::TractorFailureCode;
use liberty_game::common::notifications::EquipActivatedNotification;
use liberty_game::common::notifications::EquipDeactivatedNotification;
use liberty_game::common::notifications::EquipDisconnectingNotification;
use liberty_game::common::notifications::Notification;
use liberty_game::common::notifications::TractorArmFailedNotification;
use liberty_game::common::notifications::TractorRefusedNotification;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_TRACTOR_TRACTOR_FAILURE: u32 = NicknameId::create(Some("nnv_tractor_failure"));
    static CLIENT_TRACTOR_TARGET_OUT_OF_RANGE: u32 = NicknameId::create(Some("target_out_of_range"));
}

pub struct ClientTractor {
    pub this: Weak<Self>,
    pub base: ClientEquipBase,
    pub beam: Rc<EffectInstance>,
    pub operating: Rc<EffectInstance>,
    pub operating_effect: Option<Rc<EffectArchetype>>,
    pub complete_sound: Option<Rc<dyn ArchetypeClientSoundArchetype>>,
}

impl ClientTractor {
    pub fn tractor_failure() -> u32 {
        CLIENT_TRACTOR_TRACTOR_FAILURE.with(|id| *id)
    }
    pub fn target_out_of_range() -> u32 {
        CLIENT_TRACTOR_TARGET_OUT_OF_RANGE.with(|id| *id)
    }
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        let client_archetype = client_archetype_of_equipment::<ArchetypeClientTractor>(equipment);
        let mut operating_effect = None;
        if !client_archetype.operating_effect.get().is_empty() {
            operating_effect = EffectArchetype::find(client_archetype.operating_effect.get().id);
            if let Some(operating_effect) = &operating_effect {
                operating_effect.add_ref();
            }
        }
        let mut complete_sound = None;
        if !client_archetype.tractor_complete_sound.get().is_empty() {
            complete_sound =
                ArchetypeClientIniSound::find(client_archetype.tractor_complete_sound.get());
            if let Some(complete_sound) = &complete_sound {
                complete_sound.add_ref();
            }
        }
        connect_client_equipment(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientEquipBase::new(equipment.clone(), owner.clone()),
            beam: EffectInstance::new(),
            operating: EffectInstance::new(),
            operating_effect,
            complete_sound,
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn say_failure(code: TractorFailureCode) {
        match code {
            TractorFailureCode::OutOfRange => Messaging::say(Self::target_out_of_range()),
            TractorFailureCode::NoCargoRoom
            | TractorFailureCode::NoBatteryRoom
            | TractorFailureCode::NoRepairKitRoom
            | TractorFailureCode::NoAmmoRoom => {
                Messaging::say(Self::tractor_failure());
            }
            _ => {}
        }
    }
    pub fn item_tractored(&self, item: ObjectId, count: u32) {
        if self
            .base
            .equipment
            .borrow()
            .as_ref()
            .is_none_or(|equipment| equipment.is_destroyed())
        {
            return;
        }

        let equipment = self.required_tractor();
        if let Some(arm) = equipment.get_tractor_arm(item) {
            let units_left = arm
                .get_target()
                .map_or(0, |loot| loot.units.get().wrapping_sub(count) as i32);
            if units_left > 0 {
                return;
            }
            if same_client_object(Some(&self.base.owner), Space::get_player().as_ref())
                || !GameMode::is_single_player()
            {
                equipment.remove_target(item);
            }
        }
    }
    pub fn start_beam(&self) {
        let effect = TractorEffect::new();
        let started = effect.init(self.rc());
        if started {
            let temporary = EffectInstance::new_effect(Some(effect.clone()));
            self.base
                .owner
                .client_game_object_base()
                .effects
                .add(&temporary);
            temporary.delete();
            let beam_copy = EffectInstance::new_effect(Some(effect.clone()));
            self.beam.copy_from(&beam_copy);
            beam_copy.delete();
        }
        effect.release();
    }
    pub fn required_tractor(&self) -> Rc<TractorEquip> {
        self.required_equipment()
            .downcast::<TractorEquip>()
            .expect("Specified cast is not valid.")
    }
    pub fn required_client_archetype(&self) -> Rc<ArchetypeClientTractor> {
        client_archetype_of_equipment(&self.required_equipment())
    }
}

impl ClientEquip for ClientTractor {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        if let Some(operating_effect) = &self.operating_effect {
            operating_effect.release();
        }
        if let Some(complete_sound) = &self.complete_sound {
            complete_sound.release();
        }
        self.operating.delete();
        self.beam.delete();
        crate::flight::client_equip_delete(self);
    }
}

impl INotify for ClientTractor {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        let owner = &self.base.owner;
        let effects = &owner.client_game_object_base().effects;
        if notification_as::<EquipDisconnectingNotification>(notification).is_some() {
            effects.remove(&self.beam);
            effects.remove(&self.operating);
        } else if notification_as::<EquipActivatedNotification>(notification).is_some() {
            self.start_beam();
            if self.operating_effect.is_some() {
                CreateEffectFactory::basic().create_archetype_owner_engine_instance(
                    self.operating_effect.as_ref(),
                    Some(&owner.space_object_rc()),
                    owner.get_instance().as_ref(),
                    Transform::identity(),
                    Some(&self.operating),
                );
            }
        } else if notification_as::<EquipDeactivatedNotification>(notification).is_some() {
            let parameters = PlayOptions::new();
            parameters
                .position
                .set(self.required_tractor().get_source_position());
            parameters.is3d.set(true);
            Sound::play(self.complete_sound.as_ref(), Some(&parameters), false);
            effects.remove(&self.beam);
            effects.remove(&self.operating);
        } else if let Some(refused) = notification_as::<TractorRefusedNotification>(notification) {
            if same_client_object(Some(owner), Space::get_player().as_ref())
                && self.required_tractor().count_active_arms() == 0
            {
                Self::say_failure(refused.code());
            }
        } else if let Some(failed) = notification_as::<TractorArmFailedNotification>(notification)
            && same_client_object(Some(owner), Space::get_player().as_ref())
            && self.required_tractor().count_active_arms() == 1
        {
            Self::say_failure(failed.arm().error_code.get());
        }

        crate::flight::client_equip_notify(self, notification);
    }
}
