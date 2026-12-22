use crate::audio::ClientSoundManager;
use crate::common::ArchetypeClientGun;
use crate::common::ArchetypeClientIniSound;
use crate::common::Sound;
use crate::common::SoundSource;
use crate::common::SoundSource3DBase;
use crate::flight::ClientBeam;
use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::ClientLauncher;
use crate::flight::ClientLauncherBase;
use crate::flight::CurrentSystem;
use crate::flight::ObjectDatabase;
use crate::flight::Space;
use crate::flight::client_archetype_of_equipment;
use crate::flight::connect_client_equipment;
use crate::flight::notification_as;
use crate::flight::same_client_object;
use crate::screens::Messaging;
use crate::screens::Player;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ArchetypeMunition;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::AttachedEquip;
use liberty_game::common::ClientId;
use liberty_game::common::Equip;
use liberty_game::common::GameMode;
use liberty_game::common::GunEquip;
use liberty_game::common::INotify;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::Projectile;
use liberty_game::common::ProjectileCreateParameters;
use liberty_game::common::ProjectileCreateParametersBase;
use liberty_game::common::notifications::EquipDisconnectingNotification;
use liberty_game::common::notifications::Notification;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_GUN_GUN_DESTROYED: u32 = NicknameId::create(Some("gun_destroyed"));
    static CLIENT_GUN_LAUNCHER_DESTROYED: u32 = NicknameId::create(Some("launcher_destroyed"));
    static CLIENT_GUN_TURRET_DESTROYED: u32 = NicknameId::create(Some("turret_destroyed"));
}

pub struct ClientGun {
    pub this: Weak<Self>,
    pub base: ClientLauncherBase,
    pub turret_sound: Option<Rc<dyn SoundSource>>,
}

impl ClientGun {
    pub fn gun_destroyed() -> u32 {
        CLIENT_GUN_GUN_DESTROYED.with(|id| *id)
    }
    pub fn launcher_destroyed() -> u32 {
        CLIENT_GUN_LAUNCHER_DESTROYED.with(|id| *id)
    }
    pub fn turret_destroyed() -> u32 {
        CLIENT_GUN_TURRET_DESTROYED.with(|id| *id)
    }
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        let base = ClientLauncherBase::new(equipment, owner);
        let mut turret_sound: Option<Rc<dyn SoundSource>> = None;
        let turret_sound_name = client_archetype_of_equipment::<ArchetypeClientGun>(equipment)
            .turret_sound
            .get();
        if !turret_sound_name.is_empty() && ClientSoundManager::is_available() {
            Sound::add_archetype_reference(turret_sound_name);
            let source: Rc<dyn SoundSource> = SoundSource3DBase::new_rc();
            source.set_loop(true);
            source.attach(
                equipment
                    .downcast::<GunEquip>()
                    .expect("Specified cast is not valid.")
                    .get_root_instance()
                    .as_ref(),
                Transform::identity(),
            );
            turret_sound = Some(source);
        }
        connect_client_equipment(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            turret_sound,
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn launch_beams(&self, target: Vector) {
        let launches = self.required_launcher().compute_launch_info(target);
        for (barrel_index, launch) in launches.iter().enumerate() {
            let beam = ClientBeam::new();
            let projectile: Rc<dyn ArchetypeRoot> = self.required_projectile_archetype();
            projectile.load();
            beam.make_common_object(&projectile);
            projectile.release();

            let parameters = ProjectileCreateParametersBase::new_rc();
            *parameters.base.object_database.borrow_mut() = Some(ObjectDatabase::instance());
            parameters.base.owner_player.set(Player::client_id());
            parameters.base.id.set(ObjectId::none());
            parameters.base.position.set(launch.position.get());
            parameters.base.orientation.set(launch.orientation.get());
            parameters.base.velocity.set(launch.velocity.get());
            parameters
                .owner
                .set(self.required_equipment().get_owner().get_id());
            beam.common_beam().initialize_create_parameters(
                &(parameters.clone() as Rc<dyn ProjectileCreateParameters>),
            );

            let mut is_player_shot = false;
            let mut position = Vector::default();
            let mut velocity = Vector::default();
            if same_client_object(Some(&self.base.base.owner), Space::get_player().as_ref()) {
                is_player_shot = true;
                self.required_launcher()
                    .compute_projectile_position_and_velocity_one_barrel(
                        &mut position,
                        &mut velocity,
                        barrel_index as i32,
                        target,
                    );
            } else {
                velocity = parameters.base.velocity.get();
            }
            beam.start(velocity, is_player_shot);
            projectile.required_client_object().load();
            ObjectDatabase::add(&(beam as Rc<dyn ClientGameObject>));
        }
    }
    pub fn required_gun(&self) -> Rc<GunEquip> {
        self.required_equipment()
            .downcast::<GunEquip>()
            .expect("Specified cast is not valid.")
    }
    pub fn required_client_archetype(&self) -> Rc<ArchetypeClientGun> {
        client_archetype_of_equipment(&self.required_equipment())
    }
    pub fn required_munition(&self) -> Rc<ArchetypeMunition> {
        let projectile: Rc<dyn Any> = self.required_projectile_archetype();
        projectile
            .downcast::<ArchetypeMunition>()
            .expect("Specified cast is not valid.")
    }
}

impl ClientEquip for ClientGun {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        if let Some(turret_sound) = &self.turret_sound {
            turret_sound.stop();
            turret_sound.release();
        }
        crate::flight::client_launcher_delete(self);
    }
    fn update(&self, delta_time: f32) -> bool {
        if self.client_equip_base().equipment.borrow().is_some()
            && let Some(turret_sound) = &self.turret_sound
        {
            if self.required_gun().is_joint_in_motion() {
                turret_sound.play_from(
                    ArchetypeClientIniSound::find(
                        Self::required_client_archetype(self).turret_sound.get(),
                    )
                    .as_ref(),
                    0,
                );
            } else {
                turret_sound.stop();
                turret_sound.attach(None, Transform::identity());
            }
        }

        crate::flight::client_launcher_update(self, delta_time)
    }
}

impl ClientLauncher for ClientGun {
    fn client_launcher_base(&self) -> &ClientLauncherBase {
        &self.base
    }
    fn client_launcher_rc(&self) -> Rc<dyn ClientLauncher> {
        self.rc()
    }
    fn fire(&self, target: Vector) -> bool {
        let fired = crate::flight::client_launcher_fire(self, target);
        if fired && !self.required_munition().is_guided() {
            self.launch_beams(target);
        }
        fired
    }
    fn fired(&self, target: Vector) {
        if self.client_equip_base().equipment.borrow().is_some() {
            self.fire_effects();
            if !GameMode::is_single_player() {
                self.required_launcher().consume_fire_resources();
            }
            let owner = &self.client_equip_base().owner;
            CurrentSystem::on_player_fired(owner.get_id());
            if owner.owner_player() != ClientId::none() {
                self.required_gun().set_target_point(target);
            }
            if !self.required_munition().is_guided() {
                self.launch_beams(target);
            }
        }
    }
}

impl INotify for ClientGun {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        if notification_as::<EquipDisconnectingNotification>(notification).is_some() {
            if self.owner_is_living_player() {
                let gun = self.required_gun();
                if gun.gun_archetype().auto_turret.get() {
                    Messaging::say(Self::turret_destroyed());
                } else if gun.munition_archetype().is_guided() {
                    Messaging::say(Self::launcher_destroyed());
                } else {
                    Messaging::say(Self::gun_destroyed());
                }
            }
            if let Some(turret_sound) = &self.turret_sound {
                turret_sound.stop();
                turret_sound.attach(None, Transform::identity());
                let turret_sound_name = Self::required_client_archetype(self).turret_sound.get();
                if !turret_sound_name.is_empty() {
                    Sound::release_archetype(turret_sound_name);
                }
            }
        }

        crate::flight::client_launcher_notify(self, notification);
    }
}
