use crate::bases::ClientObjectsTrait;
use crate::common::ArchetypeClient;
use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientMunition;
use crate::common::ArchetypeClientShieldGenerator;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::PlayOptions;
use crate::common::Sound;
use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::CollisionContact;
use crate::flight::CreateEffectFactory;
use crate::flight::EffectInstance;
use crate::flight::Space;
use crate::flight::client_game_object::ClientObjectCast;
use crate::flight::connect_client_equipment;
use crate::flight::notification_as;
use crate::flight::same_client_object;
use crate::screens::Messaging;
use liberty_engine::mathematics::Transform;
use liberty_game::common::ArchetypeMunition;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::AttachedEquip;
use liberty_game::common::Equip;
use liberty_game::common::GameConstants;
use liberty_game::common::INotify;
use liberty_game::common::NicknameId;
use liberty_game::common::ShieldConstants;
use liberty_game::common::ShieldEquip;
use liberty_game::common::Ship;
use liberty_game::common::notifications::EquipActivatedNotification;
use liberty_game::common::notifications::EquipDeactivatedNotification;
use liberty_game::common::notifications::Notification;
use liberty_game::common::notifications::RemoveShieldGeneratorNotification;
use liberty_game::common::notifications::SetShieldInternalNotification;
use liberty_game::common::notifications::ShieldOfflineNotification;
use liberty_game::common::notifications::UpdateShieldHealthNotification;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_SHIELD_SHIELD_ACTIVATED: u32 = NicknameId::create(Some("shield_activated"));
    static CLIENT_SHIELD_SHIELD_DEACTIVATED: u32 = NicknameId::create(Some("shield_deactivated"));
    static CLIENT_SHIELD_SHIELD_FAILED: u32 = NicknameId::create(Some("nnv_shield_failed"));
    static CLIENT_SHIELD_SHIELD_RESTORED: u32 = NicknameId::create(Some("shield_restored"));
}

pub struct ClientShield {
    pub this: Weak<Self>,
    pub base: ClientEquipBase,
    pub collapse_sound: RefCell<Option<Rc<dyn ArchetypeClientSoundArchetype>>>,
    pub rebuilt_sound: RefCell<Option<Rc<dyn ArchetypeClientSoundArchetype>>>,
}

impl ClientShield {
    pub fn shield_activated() -> u32 {
        CLIENT_SHIELD_SHIELD_ACTIVATED.with(|id| *id)
    }
    pub fn shield_deactivated() -> u32 {
        CLIENT_SHIELD_SHIELD_DEACTIVATED.with(|id| *id)
    }
    pub fn shield_failed() -> u32 {
        CLIENT_SHIELD_SHIELD_FAILED.with(|id| *id)
    }
    pub fn shield_restored() -> u32 {
        CLIENT_SHIELD_SHIELD_RESTORED.with(|id| *id)
    }
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        let client = connect_client_equipment(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientEquipBase::new(equipment.clone(), owner.clone()),
            collapse_sound: RefCell::new(None),
            rebuilt_sound: RefCell::new(None),
        }));
        client.load_sounds();
        client
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn root_transform(&self) -> Transform {
        let shield = self
            .required_equipment()
            .downcast::<ShieldEquip>()
            .expect("Specified cast is not valid.");
        shield
            .get_root_instance()
            .map_or(Transform::identity(), |instance| instance.transform())
    }
    pub fn client_archetype(&self) -> Option<Rc<ArchetypeClientShieldGenerator>> {
        let equipment = self.base.equipment.borrow().clone()?;
        let generator = equipment
            .downcast::<ShieldEquip>()
            .expect("Specified cast is not valid.")
            .shield_generator_archetype()?;
        let client_object = generator
            .archetype_root_base()
            .client_object
            .borrow()
            .clone()?;
        Some(ArchetypeClient::cast_object(&client_object).expect("Specified cast is not valid."))
    }
    pub fn load_sounds(&self) {
        if let Some(client_archetype) = self.client_archetype() {
            let collapse_sound = client_archetype.shield_collapse_sound.get();
            if !collapse_sound.is_empty() {
                let collapse_sound = ArchetypeClientIniSound::find(collapse_sound)
                    .expect("The shield has no collapse sound.");
                *self.collapse_sound.borrow_mut() = Some(collapse_sound.clone());
                collapse_sound.add_ref();
            }
            let rebuilt_sound = client_archetype.shield_rebuilt_sound.get();
            if !rebuilt_sound.is_empty() {
                let rebuilt_sound = ArchetypeClientIniSound::find(rebuilt_sound)
                    .expect("The shield has no rebuilt sound.");
                *self.rebuilt_sound.borrow_mut() = Some(rebuilt_sound.clone());
                rebuilt_sound.add_ref();
            }
        }
    }
    pub fn release_sounds(&self) {
        let collapse_sound = self.collapse_sound.borrow_mut().take();
        if let Some(collapse_sound) = collapse_sound {
            collapse_sound.release();
        }
        let rebuilt_sound = self.rebuilt_sound.borrow_mut().take();
        if let Some(rebuilt_sound) = rebuilt_sound {
            rebuilt_sound.release();
        }
    }
    pub fn hit(&self, collision: &Rc<CollisionContact>, other: &Rc<dyn ClientGameObject>) {
        if let Some(client_archetype) = self.client_archetype() {
            let owner = &self.base.owner;
            let speed = (other.get_velocity() - owner.get_velocity()).magnitude();
            let damage = other.get_mass() * GameConstants::collision_damage_factor() * speed;
            let effect = client_archetype.get_hit_effect_f32(damage);

            let instance = EffectInstance::new();
            owner.add_hit_effect(
                other.get_id(),
                effect.as_ref(),
                collision.position.get(),
                collision.normal.get(),
            );
            let instance_effect = instance.effect.borrow().clone();
            if let Some(instance_effect) = instance_effect {
                instance_effect.set_strength(self.required_equipment().get_relative_health());
            }
            instance.delete();
        }
    }
    pub fn hit_by_munition(
        &self,
        collision: &Rc<CollisionContact>,
        munition: &Rc<dyn ClientGameObject>,
    ) {
        if let Some(client_archetype) = self.client_archetype() {
            let owner = &self.base.owner;
            let projectile = munition
                .required_common_object()
                .as_projectile()
                .expect("Specified cast is not valid.");
            let archetype: Rc<dyn ArchetypeRoot> = projectile.projectile_archetype();
            let munition_archetype = (archetype.clone() as Rc<dyn Any>)
                .downcast::<ArchetypeMunition>()
                .expect("Specified cast is not valid.");
            let damage = munition_archetype.hull_damage.get()
                * ShieldConstants::hull_damage_factor()
                + munition_archetype.energy_damage.get();
            let effect = client_archetype.get_hit_effect_f32(damage);

            let instance = EffectInstance::new();
            let attacker = munition
                .required_common_object()
                .as_munition()
                .expect("Specified cast is not valid.")
                .get_owner();
            owner.add_hit_effect(
                attacker,
                effect.as_ref(),
                collision.position.get(),
                collision.normal.get(),
            );
            let instance_effect = instance.effect.borrow().clone();
            if let Some(instance_effect) = instance_effect {
                instance_effect.set_strength(self.required_equipment().get_relative_health());
            }

            let client_munition = archetype.require_client_object::<ArchetypeClientMunition>();
            owner.add_impact_effect(
                client_munition.get_hit_effect_default().as_ref(),
                collision.position.get(),
                collision.normal.get(),
                munition.required_common_object().get_velocity(),
                None,
            );
            instance.delete();
        }
    }
    pub fn play_sound_at(
        sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
        transform: Transform,
    ) {
        let parameters = PlayOptions::new();
        parameters.position.set(transform.translation);
        parameters.is3d.set(true);
        Sound::play(sound, Some(&parameters), false);
    }
}

impl ClientEquip for ClientShield {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        self.release_sounds();
        crate::flight::client_equip_delete(self);
    }
}

impl INotify for ClientShield {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        let owner = &self.base.owner;
        if notification_as::<EquipActivatedNotification>(notification).is_some() {
            if same_client_object(Some(owner), Space::get_player().as_ref()) {
                Messaging::say(Self::shield_activated());
            }
        } else if notification_as::<EquipDeactivatedNotification>(notification).is_some() {
            if same_client_object(Some(owner), Space::get_player().as_ref())
                && !owner
                    .required_common_object()
                    .downcast::<Ship>()
                    .expect("Specified cast is not valid.")
                    .is_launching()
            {
                Messaging::say(Self::shield_deactivated());
            }
        } else if notification_as::<ShieldOfflineNotification>(notification).is_some() {
            if !owner.is_fused() {
                if self.owner_is_living_player() {
                    Messaging::say(Self::shield_failed());
                }

                let transform = self.root_transform();
                if let Some(client_archetype) = self.client_archetype() {
                    CreateEffectFactory::basic().create(
                        client_archetype.shield_collapse_particle.get(),
                        transform,
                        self.required_equipment().get_owner().get_velocity(),
                        None,
                    );
                }
                let collapse_sound = self.collapse_sound.borrow().clone();
                if collapse_sound.is_some() {
                    Self::play_sound_at(collapse_sound.as_ref(), transform);
                }
            }
        } else if notification_as::<UpdateShieldHealthNotification>(notification).is_some() {
            if self.owner_is_living_player() {
                Messaging::say(Self::shield_restored());
            }
        } else if let Some(shield) = notification_as::<SetShieldInternalNotification>(notification)
        {
            let rebuilt_sound = self.rebuilt_sound.borrow().clone();
            if shield.online() && rebuilt_sound.is_some() {
                Self::play_sound_at(rebuilt_sound.as_ref(), self.root_transform());
            }
            owner.require_client_equipped_object().notify(notification);
        } else if notification_as::<RemoveShieldGeneratorNotification>(notification).is_some() {
            self.release_sounds();
            self.load_sounds();
        }

        crate::flight::client_equip_notify(self, notification);
    }
}
