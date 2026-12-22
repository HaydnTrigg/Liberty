use crate::ClientMain;
use crate::bases::ClientObjectsTrait;
use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientLauncher;
use crate::common::ArchetypeClientProjectile;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::EffectArchetype;
use crate::common::Rgba;
use crate::common::Sound;
use crate::common::SoundSource;
use crate::common::SoundSource3DBase;
use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::ClientShip;
use crate::flight::CreateEffectFactory;
use crate::flight::CurrentSystem;
use crate::flight::EffectInstance;
use crate::flight::EffectType;
use crate::flight::ExplosionResources;
use crate::flight::GameLightBase;
use crate::flight::LightAnimations;
use crate::flight::ParticleEffect;
use crate::flight::ParticleEffectBase;
use crate::flight::ScriptHandle;
use crate::flight::Space;
use crate::flight::client_archetype_of_equipment;
use crate::flight::client_game_object::ClientObjectCast;
use crate::flight::connect_client_equipment;
use crate::flight::notification_as;
use crate::flight::same_client_object;
use crate::screens::Player;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::animation::{AnimationOptions, ScriptStart};
use liberty_game::common::AnimationDatabase;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeExplosion;
use liberty_game::common::ArchetypeProjectile;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::Equip;
use liberty_game::common::FireResult;
use liberty_game::common::GameMode;
use liberty_game::common::INotify;
use liberty_game::common::IdString;
use liberty_game::common::LauncherEquip;
use liberty_game::common::NicknameId;
use liberty_game::common::Ship;
use liberty_game::common::notifications::EquipDisconnectingNotification;
use liberty_game::common::notifications::Notification;
use liberty_game::server::FireWeaponRequest;
use liberty_platform::Log;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_LAUNCHER_MULTI_SPARKS: u32 = NicknameId::create(Some("multi_sparks02"));
}

pub struct ClientLauncherBase {
    pub this: Weak<Self>,
    pub base: ClientEquipBase,
    pub script: Rc<ScriptHandle>,
    pub dry_fire_sound: Option<Rc<dyn ArchetypeClientSoundArchetype>>,
    pub shot_sound: Option<Rc<dyn ArchetypeClientSoundArchetype>>,
    pub one_shot_source: RefCell<Option<Rc<dyn SoundSource>>>,
    pub constant_effect: Option<Rc<EffectArchetype>>,
    pub explosion: Option<Rc<ArchetypeExplosion>>,
    pub flashes: RefCell<Vec<Rc<dyn ParticleEffect>>>,
    pub sparks_archetype: Option<Rc<EffectArchetype>>,
    pub sparks: Rc<EffectInstance>,
}

impl ClientLauncherBase {
    pub fn multi_sparks() -> u32 {
        CLIENT_LAUNCHER_MULTI_SPARKS.with(|id| *id)
    }
    pub const FIRE_AHEAD_DISTANCE: f32 = 1.0e10;
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Self {
        let base = ClientEquipBase::new(equipment.clone(), owner.clone());
        let script = ScriptHandle::new();
        let launcher = equipment
            .as_launcher_equip()
            .expect("Specified cast is not valid.");
        let archetype = launcher.launcher_archetype();
        let use_animation = archetype
            .archetype_launcher_base()
            .use_animation
            .borrow()
            .value();
        if !use_animation.is_empty() {
            script.create(
                archetype.get_script_set().as_ref(),
                launcher.get_root_instance().as_ref(),
                Some(&use_animation),
            );
        }

        let client_archetype =
            client_archetype_of_equipment::<dyn ArchetypeClientLauncher>(equipment);
        let mut dry_fire_sound = None;
        let dry_fire_sound_name = client_archetype
            .archetype_client_launcher_base()
            .dry_fire_sound
            .get();
        if !dry_fire_sound_name.is_empty() {
            dry_fire_sound = ArchetypeClientIniSound::find(dry_fire_sound_name);
            if let Some(sound) = &dry_fire_sound {
                sound.add_ref();
            }
        }

        let projectile_archetype = launcher.required_projectile();
        let projectile_root: Rc<dyn ArchetypeRoot> = projectile_archetype.clone();
        let projectile = projectile_root.require_client_object::<dyn ArchetypeClientProjectile>();
        let mut shot_sound = None;
        let one_shot_sound = projectile
            .archetype_client_projectile_base()
            .one_shot_sound
            .get();
        if !one_shot_sound.is_empty() {
            shot_sound = ArchetypeClientIniSound::find(one_shot_sound);
            if let Some(sound) = &shot_sound {
                sound.add_ref();
            }
        }
        let mut constant_effect = None;
        let constant_effect_name = projectile
            .archetype_client_projectile_base()
            .constant_effect
            .get();
        if !constant_effect_name.is_empty() {
            constant_effect = EffectArchetype::find(constant_effect_name.id);
            if let Some(effect) = &constant_effect {
                effect.add_ref();
            } else {
                Log::error(&format!(
                    "{}: [Effect] const_effect_name {} is missing from effects.ini.",
                    projectile_archetype
                        .archetype_root_base()
                        .nickname
                        .get()
                        .get_string(),
                    constant_effect_name.get_string()
                ));
            }
        }

        let mut explosion = None;
        let explosion_archetype = projectile_archetype
            .archetype_root_base()
            .explosion_archetype
            .get();
        if !explosion_archetype.is_empty() {
            explosion = Archetype::get_explosion(explosion_archetype);
            if explosion.is_some() {
                ExplosionResources::add_reference(explosion.as_ref());
            }
        }

        let sparks_archetype = EffectArchetype::find(Self::multi_sparks());
        if let Some(sparks_archetype) = &sparks_archetype {
            sparks_archetype.add_ref();
        }
        Self {
            this: Weak::new(),
            base,
            script,
            dry_fire_sound,
            shot_sound,
            one_shot_source: RefCell::new(None),
            constant_effect,
            explosion,
            flashes: RefCell::new(Vec::new()),
            sparks_archetype,
            sparks: EffectInstance::new(),
        }
    }
    pub fn new_rc(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        connect_client_equipment(Rc::new_cyclic(|this| {
            let mut value = Self::new(equipment, owner);
            value.this = this.clone();
            value
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait ClientLauncher: ClientEquip {
    fn client_launcher_base(&self) -> &ClientLauncherBase;
    fn client_launcher_rc(&self) -> Rc<dyn ClientLauncher>;
    fn play_one_shot(&self, position: Vector, count: i32) {
        let base = self.client_launcher_base();
        let Some(shot_sound) = &base.shot_sound else {
            return;
        };

        if base.one_shot_source.borrow().is_none() {
            *base.one_shot_source.borrow_mut() = Some(SoundSource3DBase::new_rc());
        }
        let one_shot_source = base
            .one_shot_source
            .borrow()
            .clone()
            .expect("The launcher has a sound source.");
        one_shot_source.set_position(position);
        one_shot_source
            .set_volume((shot_sound.get_attenuation() * (count - 1)).wrapping_neg() as f32);
        one_shot_source.set_pitch(shot_sound.get_pitch());
        if !one_shot_source.is_on() {
            one_shot_source.play_from(Some(shot_sound), 0);
        } else {
            one_shot_source.set_offset(0);
        }
    }
    fn one_shot_sound(&self) -> IdString {
        let mut name = IdString::new();
        if let Some(shot_sound) = &self.client_launcher_base().shot_sound
            && let Some(sound) = shot_sound.get_lod_sound()
        {
            name = sound.archetype_client_sound_archetype_base().nickname.get();
        }
        name
    }
    fn fire_effects(&self) {
        let equipment = self.client_equip_base().equipment.borrow().clone();
        let Some(equipment) = equipment.filter(|equipment| !equipment.is_destroyed()) else {
            return;
        };
        let client_archetype = ClientLauncher::required_client_archetype(self);
        let client_archetype = client_archetype.archetype_client_launcher_base();
        let position = self.required_launcher().get_barrel_world_position(0);

        let base = self.client_launcher_base();
        let handle = base.script.handle.borrow().clone();
        if let Some(handle) = handle {
            handle.start(ScriptStart::new(AnimationOptions::default(), 0.0));
            AnimationDatabase::add_script(Some(&handle));
        }

        let owner = &self.client_equip_base().owner;
        let player_ship = Space::get_player()
            .and_then(|player| player.linked_space_object_base().link.common_object())
            .and_then(|object| object.downcast::<Ship>());
        if player_ship.is_some_and(|ship| {
            std::ptr::addr_eq(Rc::as_ptr(&ship), Rc::as_ptr(&equipment.get_owner()))
        }) {
            let light_animation = client_archetype.light_animation.borrow().clone();
            if light_animation.is_empty() {
                return;
            }

            let Some(animation) = LightAnimations::find_animation(Some(&light_animation)) else {
                Log::warning(&format!(
                    "light animation ({light_animation}) is not defined"
                ));
                return;
            };

            let Some(light) = GameLightBase::create(
                position,
                Rgba::new_u8_u8_u8_u8(255, 255, 255, 255).into(),
                client_archetype.flash_radius.get(),
            ) else {
                Log::warning(&format!(
                    "Light creation for gun failed: {}",
                    self.required_equipment()
                        .get_archetype()
                        .archetype_root_base()
                        .nickname
                        .get()
                        .get_string()
                ));
                return;
            };

            light.set_velocity(owner.get_velocity());
            if !light.play(Some(&animation), 1.0, 1.0, 0.0) {
                light.disable();
            }
            light.release();
        }

        let flash_particle_name = client_archetype.flash_particle_name.get();
        if flash_particle_name.is_empty() {
            return;
        }

        let flashes = base.flashes.borrow().clone();
        for old in flashes {
            old.release_alchemy();
            old.stop();
            old.release();
        }
        base.flashes.borrow_mut().clear();

        let barrels = self
            .required_launcher()
            .launcher_equip_base()
            .barrels
            .borrow()
            .clone();
        for barrel in barrels {
            let flash_effect = EffectArchetype::find(flash_particle_name.id);
            let flash: Rc<dyn ParticleEffect> = ParticleEffectBase::new_rc(EffectType::None);
            flash.attach(
                Some(&owner.space_object_rc()),
                Some(&barrel.hardpoint),
                Transform::new(barrel.orientation, barrel.position),
            );
            if flash.start_effect(flash_effect.as_ref()) {
                base.flashes.borrow_mut().push(flash);
            } else {
                flash.release();
            }
        }
    }
    fn fire_ahead(&self) -> bool {
        client_launcher_fire_ahead(self)
    }
    fn fire(&self, target: Vector) -> bool {
        client_launcher_fire(self, target)
    }
    fn fired(&self, target: Vector) {
        client_launcher_fired(self, target)
    }
    fn required_launcher(&self) -> Rc<dyn LauncherEquip> {
        self.required_equipment()
            .as_launcher_equip()
            .expect("Specified cast is not valid.")
    }
    fn required_client_archetype(&self) -> Rc<dyn ArchetypeClientLauncher> {
        client_archetype_of_equipment(&self.required_equipment())
    }
    fn required_projectile_archetype(&self) -> Rc<dyn ArchetypeProjectile> {
        self.required_launcher().required_projectile()
    }
}

pub fn client_launcher_delete<This: ClientLauncher + ?Sized>(this: &This) {
    let base = this.client_launcher_base();
    let one_shot_source = base.one_shot_source.borrow().clone();
    if let Some(one_shot_source) = one_shot_source {
        one_shot_source.stop();
        one_shot_source.release();
        *base.one_shot_source.borrow_mut() = None;
    }
    let flashes = base.flashes.borrow().clone();
    for flash in flashes {
        flash.attach(None, None, Transform::identity());
        flash.stop();
        flash.release();
    }
    base.flashes.borrow_mut().clear();
    if base.explosion.is_some() {
        ExplosionResources::release(base.explosion.as_ref());
    }
    if let Some(constant_effect) = &base.constant_effect {
        constant_effect.release();
    }
    if let Some(shot_sound) = &base.shot_sound {
        shot_sound.release();
    }
    if let Some(dry_fire_sound) = &base.dry_fire_sound {
        dry_fire_sound.release();
    }
    let handle = base.script.handle.borrow().clone();
    AnimationDatabase::remove_script(handle.as_ref());
    base.script.release();
    if let Some(sparks_archetype) = &base.sparks_archetype {
        sparks_archetype.release();
    }
    base.sparks.release();
    base.sparks.delete();
    base.script.delete();
    crate::flight::client_equip_delete(this);
}

pub fn client_launcher_notify<This: ClientLauncher + ?Sized>(
    this: &This,
    notification: &Rc<dyn Notification>,
) {
    if notification_as::<EquipDisconnectingNotification>(notification).is_some() {
        let base = this.client_launcher_base();
        let handle = base.script.handle.borrow().clone();
        AnimationDatabase::remove_script(handle.as_ref());
        base.script.release();
        this.client_equip_base()
            .owner
            .client_game_object_base()
            .effects
            .remove(&base.sparks);
        let flashes = base.flashes.borrow().clone();
        for flash in flashes {
            flash.stop();
            flash.release();
        }
        base.flashes.borrow_mut().clear();
    }

    crate::flight::client_equip_notify(this, notification);
}

pub fn client_launcher_update<This: ClientLauncher + ?Sized>(this: &This, delta_time: f32) -> bool {
    if !GameMode::is_single_player() && this.client_equip_base().equipment.borrow().is_some() {
        let sparks = &this.client_launcher_base().sparks;
        let owner = &this.client_equip_base().owner;
        let launcher = this.required_launcher();
        if launcher.is_connected() && launcher.is_disabled() {
            if !sparks.alive() {
                CreateEffectFactory::basic().create_archetype_owner_engine_instance(
                    EffectArchetype::find(ClientLauncherBase::multi_sparks()).as_ref(),
                    Some(&owner.space_object_rc()),
                    launcher.get_root_instance().as_ref(),
                    Transform::identity(),
                    Some(sparks),
                );
            }
        } else if sparks.alive() {
            owner.client_game_object_base().effects.remove(sparks);
        }
    }

    crate::flight::client_equip_update(this, delta_time)
}

pub fn client_launcher_fire_ahead<This: ClientLauncher + ?Sized>(this: &This) -> bool {
    let position = this.required_launcher().get_average_barrel_world_position();
    let mut direction = this
        .required_launcher()
        .get_average_barrel_world_direction();
    direction.resize(ClientLauncherBase::FIRE_AHEAD_DISTANCE);
    let target = position + direction;
    let fired = this.fire(target);
    if fired {
        let packet = FireWeaponRequest::new();
        packet.object.set(this.client_equip_base().owner.get_id());
        packet
            .hardpoint_ids
            .borrow_mut()
            .push(this.required_equipment().get_id());
        packet.target.set(target);
        ClientMain::server().fire_weapon(Player::client_id(), &packet);
    }
    fired
}

pub fn client_launcher_fire<This: ClientLauncher + ?Sized>(this: &This, target: Vector) -> bool {
    let owner = &this.client_equip_base().owner;
    let launcher = this.required_launcher();
    let result = launcher.fire(target);
    if result == FireResult::Success {
        this.fire_effects();
        launcher.consume_fire_resources();
        if Space::is_player_ship(owner.get_id())
            && this
                .required_projectile_archetype()
                .archetype_projectile_base()
                .requires_ammo
                .get()
            && let Some(ammo) = Player::find_cargo(this.required_projectile_archetype().get_id())
        {
            let count = launcher.get_projectiles_per_fire() as i32;
            Player::remove_item(ammo.id.get(), count);
        }
        CurrentSystem::on_player_fired(owner.get_id());
        return true;
    }

    match result {
        FireResult::CruiseActive | FireResult::Tradelane | FireResult::CloakActive => {
            if same_client_object(Some(owner), Space::get_player().as_ref()) {
                owner.require_client::<ClientShip>().fire_failed();
            }
        }
        FireResult::AmmoRequirements
            if same_client_object(Some(owner), Space::get_player().as_ref())
                && Space::is_inside() =>
        {
            Sound::play(
                this.client_launcher_base().dry_fire_sound.as_ref(),
                None,
                false,
            );
        }
        _ => {}
    }
    false
}

pub fn client_launcher_fired<This: ClientLauncher + ?Sized>(this: &This, _target: Vector) {
    if this.client_equip_base().equipment.borrow().is_some() {
        this.fire_effects();
        if !GameMode::is_single_player() {
            this.required_launcher().consume_fire_resources();
        }
        CurrentSystem::on_player_fired(this.client_equip_base().owner.get_id());
    }
}

impl ClientEquip for ClientLauncherBase {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        client_launcher_delete(self)
    }
    fn update(&self, delta_time: f32) -> bool {
        client_launcher_update(self, delta_time)
    }
}

impl ClientLauncher for ClientLauncherBase {
    fn client_launcher_base(&self) -> &ClientLauncherBase {
        self
    }
    fn client_launcher_rc(&self) -> Rc<dyn ClientLauncher> {
        self.rc()
    }
}

impl INotify for ClientLauncherBase {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        client_launcher_notify(self, notification)
    }
}
