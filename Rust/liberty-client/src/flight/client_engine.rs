use crate::ClientConfig;
use crate::ConfigOption;
use crate::audio::ClientSoundManager;
use crate::common::ArchetypeClientEngine;
use crate::common::EffectArchetype;
use crate::common::SoundSource;
use crate::common::SoundSource3D;
use crate::flight::ClientEquip;
use crate::flight::ClientEquipBase;
use crate::flight::ClientGameObject;
use crate::flight::CreateEffectFactory;
use crate::flight::Effect;
use crate::flight::EffectReference;
use crate::flight::EffectType;
use crate::flight::EngineNozzle;
use crate::flight::EngineSource;
use crate::flight::EngineTrailEffect;
use crate::flight::ParticleEffectBase;
use crate::flight::client_archetype_of_equipment;
use crate::flight::connect_client_equipment;
use crate::flight::notification_as;
use crate::screens::Messaging;
use crate::screens::Player;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::ArchetypeEngine;
use liberty_game::common::EngineConstants;
use liberty_game::common::EngineEquip;
use liberty_game::common::EngineEquipCruiseState;
use liberty_game::common::Equip;
use liberty_game::common::ExhaustNozzleInfo;
use liberty_game::common::INotify;
use liberty_game::common::IdString;
use liberty_game::common::MotionEstimateThrustEquipType;
use liberty_game::common::NicknameId;
use liberty_game::common::Ship;
use liberty_game::common::equipment_archetype_as;
use liberty_game::common::notifications::CollisionGroupDestroyedNotification;
use liberty_game::common::notifications::CruiseStateNotification;
use liberty_game::common::notifications::EquipActivatedNotification;
use liberty_game::common::notifications::EquipDeactivatedNotification;
use liberty_game::common::notifications::EquipDisconnectingNotification;
use liberty_game::common::notifications::Notification;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_ENGINE_ENGINE_DESTROYED: u32 = NicknameId::create(Some("engine_destroyed"));
}

pub struct ClientEngine {
    pub this: Weak<Self>,
    pub base: ClientEquipBase,
    pub nozzles: RefCell<Vec<Rc<EngineNozzle>>>,
    pub effect_throttle: Cell<f32>,
    pub steady_time: Cell<f32>,
    pub cruise_time: Cell<f32>,
    pub character_loop_attenuation: Cell<f32>,
    pub max_speed: f32,
    pub cruise_state: Cell<EngineEquipCruiseState>,
    pub rumble: RefCell<Option<Rc<EngineSource>>>,
    pub character_start: RefCell<Option<Rc<EngineSource>>>,
    pub character_loop: RefCell<Option<Rc<EngineSource>>>,
    pub engine_kill: RefCell<Option<Rc<EngineSource>>>,
    pub cruise_start: RefCell<Option<Rc<EngineSource>>>,
    pub cruise_loop: RefCell<Option<Rc<EngineSource>>>,
    pub cruise_stop: RefCell<Option<Rc<EngineSource>>>,
    pub cruise_disrupt: RefCell<Option<Rc<EngineSource>>>,
    pub cruise_backfire: RefCell<Option<Rc<EngineSource>>>,
    pub disrupt_effect: Option<Rc<EffectArchetype>>,
}

impl ClientEngine {
    pub fn engine_destroyed() -> u32 {
        CLIENT_ENGINE_ENGINE_DESTROYED.with(|id| *id)
    }
    pub const AUDIO_THRUSTER_SPEED: i32 = 2;
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ClientGameObject>) -> Rc<Self> {
        let ship = owner
            .required_common_object()
            .downcast::<Ship>()
            .expect("Specified cast is not valid.");
        let mut max_speed = ship.get_speed(1.0, MotionEstimateThrustEquipType::Normal);
        if ClientConfig::get_option(ConfigOption::Audio) == Self::AUDIO_THRUSTER_SPEED {
            max_speed = ship.get_speed(1.0, MotionEstimateThrustEquipType::Thruster);
        }

        let mut disrupt_effect = None;
        let cruise_disrupt_effect =
            client_archetype_of_equipment::<ArchetypeClientEngine>(equipment)
                .cruise_disrupt_effect
                .get();
        if !cruise_disrupt_effect.is_empty() {
            let effect = EffectArchetype::find(cruise_disrupt_effect.id)
                .expect("The engine has no cruise disrupt effect.");
            effect.add_ref();
            disrupt_effect = Some(effect);
        }

        let client = connect_client_equipment(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientEquipBase::new(equipment.clone(), owner.clone()),
            nozzles: RefCell::new(Vec::new()),
            effect_throttle: Cell::new(0.0),
            steady_time: Cell::new(0.0),
            cruise_time: Cell::new(0.0),
            character_loop_attenuation: Cell::new(0.0),
            max_speed,
            cruise_state: Cell::new(EngineEquipCruiseState::Off),
            rumble: RefCell::new(None),
            character_start: RefCell::new(None),
            character_loop: RefCell::new(None),
            engine_kill: RefCell::new(None),
            cruise_start: RefCell::new(None),
            cruise_loop: RefCell::new(None),
            cruise_stop: RefCell::new(None),
            cruise_disrupt: RefCell::new(None),
            cruise_backfire: RefCell::new(None),
            disrupt_effect,
        }));
        client.create_effects();
        client.create_sounds();
        client
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn remove_effects(&self) {
        let nozzles = self.nozzles.borrow().clone();
        for nozzle in nozzles {
            Self::stop_nozzle(&nozzle);
        }
        self.nozzles.borrow_mut().clear();
    }
    fn stop_nozzle(nozzle: &Rc<EngineNozzle>) {
        for reference in [&nozzle.flame, &nozzle.trail] {
            let effect = reference.effect.borrow().clone();
            if let Some(effect) = effect {
                effect.stop();
                reference.release();
            }
        }
    }
    fn sounds(&self) -> [&RefCell<Option<Rc<EngineSource>>>; 9] {
        [
            &self.rumble,
            &self.character_start,
            &self.character_loop,
            &self.engine_kill,
            &self.cruise_start,
            &self.cruise_loop,
            &self.cruise_stop,
            &self.cruise_disrupt,
            &self.cruise_backfire,
        ]
    }
    fn start_effect(
        &self,
        effect: Rc<dyn Effect>,
        archetype: Option<&Rc<EffectArchetype>>,
        exhaust_nozzle: &Rc<ExhaustNozzleInfo>,
        offset: Transform,
        reference: &Rc<EffectReference>,
    ) {
        let hardpoint = exhaust_nozzle.hardpoint.borrow().clone();
        effect.attach(
            Some(&self.base.owner.space_object_rc()),
            hardpoint.as_ref(),
            offset,
        );
        if effect.start_effect(archetype) {
            reference.copy_from(effect.clone());
        }
        effect.release();
    }
    pub fn engine_archetype(&self) -> Rc<ArchetypeEngine> {
        equipment_archetype_as(&self.required_equipment().get_archetype())
    }
    pub fn restart_sound(sound: Option<&Rc<EngineSource>>) {
        if let Some(sound) = sound {
            if sound.is_on() {
                sound.set_offset(0);
            } else {
                sound.play();
            }
        }
    }
    pub fn stop_sound(sound: Option<&Rc<EngineSource>>) {
        if let Some(sound) = sound {
            sound.stop();
        }
    }
    pub fn ensure_playing(sound: Option<&Rc<EngineSource>>) {
        if let Some(sound) = sound.filter(|sound| !sound.is_on()) {
            sound.play();
        }
    }
    pub fn release_sound(sound: &mut Option<Rc<EngineSource>>) {
        if let Some(released) = sound.take() {
            released.stop();
            released.release();
        }
    }
    pub fn target_throttle(engine: &Rc<ClientEngine>) -> f32 {
        if !engine.required_equipment().is_active() {
            return 0.0;
        }
        if engine.required_engine().is_cruise_engaged() {
            return 1.0;
        }
        engine
            .base
            .owner
            .required_common_object()
            .downcast::<Ship>()
            .expect("Specified cast is not valid.")
            .get_throttle()
    }
    pub fn next_throttle(&self, target: f32, delta_time: f32) -> f32 {
        let effect_throttle = self.effect_throttle.get();
        let delta = (target - effect_throttle) * delta_time;
        let max_delta = delta_time * EngineConstants::max_delta_fx_throttle();
        if delta.abs() < max_delta {
            return target;
        }
        if delta > 0.0 {
            return max_delta + effect_throttle;
        }
        effect_throttle - max_delta
    }
    pub fn update_sounds(&self, throttle: f32, delta_time: f32) {
        if !self.required_equipment().is_active() {
            return;
        }

        let client_archetype = self.required_client_archetype();
        let cruise_loop = self.cruise_loop.borrow().clone();
        if !self.required_engine().is_cruise_engaged() {
            let rumble = self.rumble.borrow().clone();
            if let Some(rumble) = rumble {
                let owner = &self.base.owner;
                let mut in_lane = false;
                owner.is_using_tradelane(&mut in_lane);
                let mut speed = owner.get_velocity().magnitude();
                if f64::from(speed) > 0.001 && !in_lane {
                    Self::ensure_playing(Some(&rumble));

                    speed /= self.max_speed;
                    if ClientConfig::get_option(ConfigOption::Audio) == Self::AUDIO_THRUSTER_SPEED {
                        speed = if 1.0 < speed { 1.0 } else { speed };
                    }
                    let pitch_range = f64::from(
                        client_archetype
                            .rumble_pitch_max
                            .get()
                            .wrapping_sub(client_archetype.rumble_pitch_min.get()),
                    );
                    rumble.set_pitch(
                        (pitch_range * f64::from(speed)) as f32
                            + client_archetype.rumble_pitch_min.get() as f32,
                    );
                    let attenuation_range = f64::from(
                        client_archetype
                            .rumble_attenuation_max
                            .get()
                            .wrapping_sub(client_archetype.rumble_attenuation_min.get()),
                    );
                    rumble.set_volume(
                        (attenuation_range * f64::from(speed)) as f32
                            + client_archetype.rumble_attenuation_min.get() as f32,
                    );
                } else if rumble.is_on() {
                    rumble.stop();
                }
            }

            let character_loop = self.character_loop.borrow().clone();
            if let Some(character_loop) = character_loop {
                Self::ensure_playing(Some(&character_loop));
                if character_loop.is_on() {
                    let pitch_range = f64::from(
                        client_archetype
                            .character_pitch_max
                            .get()
                            .wrapping_sub(client_archetype.character_pitch_min.get()),
                    );
                    character_loop.set_pitch(
                        (pitch_range * f64::from(throttle)) as f32
                            + client_archetype.character_pitch_min.get() as f32,
                    );
                }
                let mut attenuation = self.character_loop_attenuation.get();
                if self.steady_time.get() < EngineConstants::throttle_steady_time() {
                    attenuation +=
                        delta_time * EngineConstants::delta_throttle_attenuation_changing();
                    attenuation = if attenuation < 0.0 { attenuation } else { 0.0 };
                } else {
                    attenuation +=
                        delta_time * EngineConstants::delta_throttle_attenuation_steady();
                    attenuation = if -EngineConstants::throttle_attenuation_range() < attenuation {
                        attenuation
                    } else {
                        -EngineConstants::throttle_attenuation_range()
                    };
                }
                self.character_loop_attenuation.set(attenuation);
                character_loop.set_volume(attenuation);
            }
        } else if let Some(cruise_loop) = cruise_loop.filter(|cruise_loop| cruise_loop.is_on()) {
            self.cruise_time.set(self.cruise_time.get() + delta_time);
            let mut volume = 0.0;
            if self.cruise_time.get() > EngineConstants::cruise_steady_time() {
                volume = (self.cruise_time.get() - EngineConstants::cruise_steady_time())
                    * EngineConstants::delta_cruise_attenuation_steady();
                volume = if -EngineConstants::cruise_attenuation_range() < volume {
                    volume
                } else {
                    -EngineConstants::cruise_attenuation_range()
                };
            }
            cruise_loop.set_volume(volume);
        } else {
            self.cruise_time.set(0.0);
        }
    }
    pub fn set_cruise_state(&self, state: EngineEquipCruiseState) {
        let [
            rumble,
            character_start,
            character_loop,
            engine_kill,
            cruise_start,
            cruise_loop,
            cruise_stop,
            cruise_disrupt,
            cruise_backfire,
        ] = self.sounds().map(|sound| sound.borrow().clone());
        match state {
            EngineEquipCruiseState::Off => {
                if self.cruise_state.get() == EngineEquipCruiseState::Charged
                    || self.cruise_state.get() == EngineEquipCruiseState::Charging
                {
                    if self.cruise_state.get() == EngineEquipCruiseState::Charged {
                        Self::restart_sound(cruise_stop.as_ref());
                        Self::stop_sound(cruise_loop.as_ref());
                    } else {
                        Self::stop_sound(cruise_start.as_ref());
                    }
                    Self::ensure_playing(rumble.as_ref());
                    Self::ensure_playing(character_loop.as_ref());
                }
            }
            EngineEquipCruiseState::Disrupted => {
                if self.cruise_state.get() == EngineEquipCruiseState::Charged {
                    Self::stop_sound(cruise_loop.as_ref());
                    Self::restart_sound(cruise_disrupt.as_ref());
                } else {
                    Self::stop_sound(cruise_start.as_ref());
                    Self::restart_sound(cruise_backfire.as_ref());
                }
                Self::ensure_playing(rumble.as_ref());
                Self::ensure_playing(character_loop.as_ref());

                if self.disrupt_effect.is_some() {
                    let mut offset = Transform::identity();
                    let nozzles = self.required_engine().nozzles.borrow().clone();
                    for nozzle in nozzles {
                        if nozzle.get_object_space_frame(&mut offset) {
                            let hardpoint = nozzle.hardpoint.borrow().clone();
                            CreateEffectFactory::basic().create_archetype_owner_engine_instance(
                                self.disrupt_effect.as_ref(),
                                Some(&self.base.owner.space_object_rc()),
                                hardpoint.as_ref(),
                                offset,
                                None,
                            );
                        }
                    }
                }
            }
            EngineEquipCruiseState::Charging => {
                Self::stop_sound(rumble.as_ref());
                Self::stop_sound(character_start.as_ref());
                Self::stop_sound(character_loop.as_ref());
                Self::stop_sound(engine_kill.as_ref());
                Self::restart_sound(cruise_start.as_ref());
            }
            EngineEquipCruiseState::Charged => {
                Self::stop_sound(rumble.as_ref());
                Self::stop_sound(character_start.as_ref());
                Self::stop_sound(character_loop.as_ref());
                Self::stop_sound(engine_kill.as_ref());
                if let Some(cruise_loop) = cruise_loop {
                    cruise_loop.play();
                }
            }
        }

        if state != EngineEquipCruiseState::Charged {
            self.cruise_time.set(0.0);
        }
        self.cruise_state.set(state);
    }
    pub fn set_killed(&self, killed: bool) {
        let [
            rumble,
            character_start,
            character_loop,
            engine_kill,
            _,
            _,
            cruise_stop,
            _,
            _,
        ] = self.sounds().map(|sound| sound.borrow().clone());
        if killed {
            Self::stop_sound(rumble.as_ref());
            Self::stop_sound(character_loop.as_ref());
            Self::stop_sound(character_start.as_ref());
            if cruise_stop.is_some_and(|cruise_stop| cruise_stop.is_on()) {
                return;
            }
            Self::restart_sound(engine_kill.as_ref());
        } else {
            Self::stop_sound(engine_kill.as_ref());
            if let Some(rumble) = rumble {
                rumble.play();
            }
            if let Some(character_loop) = character_loop {
                character_loop.play();
            }
            Self::restart_sound(character_start.as_ref());
        }
    }
    pub fn create_effects(&self) {
        let client_archetype = self.required_client_archetype();
        let find = |name: IdString| {
            if name.is_empty() {
                None
            } else {
                EffectArchetype::find(name.id)
            }
        };

        let flame_archetype = find(client_archetype.flame_effect.get());

        let mut trail_archetype = None;
        let mut player_trail_archetype = None;
        if self.base.owner.get_id() != Player::ship_id() {
            trail_archetype = find(client_archetype.trail_effect.get());
        } else {
            player_trail_archetype = find(client_archetype.trail_effect_player.get());
        }

        if flame_archetype.is_none()
            && trail_archetype.is_none()
            && player_trail_archetype.is_none()
        {
            return;
        }

        let mut offset = Transform::identity();
        let exhaust_nozzles = self.required_engine().nozzles.borrow().clone();
        for exhaust_nozzle in &exhaust_nozzles {
            if !exhaust_nozzle.get_object_space_frame(&mut offset) {
                continue;
            }

            let nozzle = Rc::new_cyclic(|this| EngineNozzle {
                this: this.clone(),
                archetype_group: exhaust_nozzle.sub_object_id.get(),
                flame: EffectReference::new(),
                trail: EffectReference::new(),
            });
            self.nozzles.borrow_mut().push(nozzle.clone());

            if flame_archetype.is_some() {
                self.start_effect(
                    ParticleEffectBase::new_rc(EffectType::None),
                    flame_archetype.as_ref(),
                    exhaust_nozzle,
                    offset,
                    &nozzle.flame,
                );
            }
            if trail_archetype.is_some() {
                self.start_effect(
                    EngineTrailEffect::new(),
                    trail_archetype.as_ref(),
                    exhaust_nozzle,
                    offset,
                    &nozzle.trail,
                );
            } else if player_trail_archetype.is_some() {
                self.start_effect(
                    ParticleEffectBase::new_rc(EffectType::None),
                    player_trail_archetype.as_ref(),
                    exhaust_nozzle,
                    offset,
                    &nozzle.trail,
                );
            }
        }
    }
    pub fn get_nozzle_center(&self, center: &mut Vector) -> i32 {
        let nozzles = self.required_engine().nozzles.borrow().clone();
        if nozzles.is_empty() {
            return 0;
        }

        let mut count = 0;
        let mut offset = Transform::identity();
        for exhaust_nozzle in nozzles {
            if exhaust_nozzle.get_object_space_frame(&mut offset) {
                let hardpoint = exhaust_nozzle.hardpoint.borrow().clone();
                let world = EngineInstance::live(hardpoint.as_ref())
                    .map_or(Transform::identity(), |hardpoint| hardpoint.transform())
                    * offset;
                let local = self.base.owner.get_transform().inverse() * world;
                *center += local.translation;
                count += 1;
            }
        }

        if count != 0 {
            *center /= count as f32;
        }
        count
    }
    pub fn create_sounds(&self) {
        let mut center = Vector::new(0.0, 0.0, 0.0);
        if self.get_nozzle_center(&mut center) == 0 && !self.engine_archetype().indestructible.get()
        {
            return;
        }
        if !ClientSoundManager::is_available() {
            return;
        }

        let offset = Transform::from_translation(center);

        let client_archetype = self.required_client_archetype();
        let inner = client_archetype.inside_sound_cone.get() as f32;
        let outer = client_archetype.outside_sound_cone.get() as f32;
        let cone_attenuation = client_archetype.outside_cone_attenuation.get();

        let create_sound = |name: IdString, cone: bool, r#loop: bool| {
            let sound = EngineSource::create(name);
            if let Some(sound) = &sound {
                if cone {
                    sound.set_cone_angles(inner, outer);
                    sound.base.cone_outside_volume.set(cone_attenuation);
                }
                sound.attach(self.base.owner.get_instance().as_ref(), offset);
                sound.set_loop(r#loop);
            }
            sound
        };

        *self.rumble.borrow_mut() = create_sound(client_archetype.rumble_sound.get(), true, true);
        *self.character_start.borrow_mut() =
            create_sound(client_archetype.character_start_sound.get(), true, false);
        *self.character_loop.borrow_mut() =
            create_sound(client_archetype.character_loop_sound.get(), true, true);
        *self.engine_kill.borrow_mut() =
            create_sound(client_archetype.engine_kill_sound.get(), false, false);
        *self.cruise_start.borrow_mut() =
            create_sound(client_archetype.cruise_start_sound.get(), true, false);
        *self.cruise_loop.borrow_mut() =
            create_sound(client_archetype.cruise_loop_sound.get(), true, true);
        *self.cruise_stop.borrow_mut() =
            create_sound(client_archetype.cruise_stop_sound.get(), true, false);
        *self.cruise_disrupt.borrow_mut() =
            create_sound(client_archetype.cruise_disrupt_sound.get(), false, false);
        *self.cruise_backfire.borrow_mut() =
            create_sound(client_archetype.cruise_backfire_sound.get(), false, false);

        let started = if self.required_engine().is_cruise_engaged() {
            vec![&self.cruise_loop]
        } else {
            vec![&self.rumble, &self.character_start, &self.character_loop]
        };
        for sound in started {
            let sound = sound.borrow().clone();
            if let Some(sound) = sound {
                sound.play();
            }
        }
    }
    pub fn release_sounds(&self) {
        for sound in self.sounds() {
            let mut released = sound.borrow_mut().take();
            Self::release_sound(&mut released);
        }
    }
    pub fn update_sound_offsets(&self) {
        let mut center = Vector::new(0.0, 0.0, 0.0);
        if self.get_nozzle_center(&mut center) == 0 && !self.engine_archetype().indestructible.get()
        {
            self.release_sounds();
        }

        let offset = Transform::from_translation(center);
        for sound in self.sounds() {
            let sound = sound.borrow().clone();
            if let Some(sound) = sound {
                sound.attach(self.base.owner.get_instance().as_ref(), offset);
            }
        }
    }
    pub fn required_engine(&self) -> Rc<EngineEquip> {
        self.required_equipment()
            .downcast::<EngineEquip>()
            .expect("Specified cast is not valid.")
    }
    pub fn required_client_archetype(&self) -> Rc<ArchetypeClientEngine> {
        client_archetype_of_equipment(&self.required_equipment())
    }
}

impl ClientEquip for ClientEngine {
    fn client_equip_base(&self) -> &ClientEquipBase {
        &self.base
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
    fn delete(&self) {
        self.remove_effects();
        self.release_sounds();
        if let Some(disrupt_effect) = &self.disrupt_effect {
            disrupt_effect.release();
        }
        crate::flight::client_equip_delete(self);
    }
    fn update(&self, delta_time: f32) -> bool {
        if self.base.equipment.borrow().is_some() {
            let throttle = self.next_throttle(Self::target_throttle(&self.rc()), delta_time);

            if throttle == self.effect_throttle.get() {
                self.steady_time.set(self.steady_time.get() + delta_time);
            } else {
                self.steady_time.set(0.0);
            }

            let max_engine_fx_throttle = EngineConstants::max_engine_fx_throttle();
            let mut strength = throttle * max_engine_fx_throttle;
            let engine = self.required_engine();
            if engine.is_cruise_engaged() {
                let elapsed = engine.cruise_charge_time_elapsed.get();
                if elapsed > 0.0 {
                    let charge_time = engine.engine_archetype().cruise_charge_time.get();
                    if charge_time > 0.0 {
                        strength = (1.0 - max_engine_fx_throttle) * (elapsed / charge_time)
                            + throttle * max_engine_fx_throttle;
                    } else {
                        strength = throttle;
                    }
                }
            }

            let nozzles = self.nozzles.borrow().clone();
            for nozzle in nozzles {
                for reference in [&nozzle.flame, &nozzle.trail] {
                    let effect = reference.effect.borrow().clone();
                    if let Some(effect) = effect {
                        effect.set_strength(if strength < 0.0 { 0.0 } else { strength });
                    }
                }
            }

            self.update_sounds(throttle, delta_time);
            self.effect_throttle.set(throttle);
        }

        crate::flight::client_equip_update(self, delta_time)
    }
}

impl INotify for ClientEngine {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        if notification_as::<EquipDeactivatedNotification>(notification).is_some() {
            self.set_killed(true);
        } else if notification_as::<EquipActivatedNotification>(notification).is_some() {
            self.set_killed(false);
        } else if notification_as::<EquipDisconnectingNotification>(notification).is_some() {
            self.remove_effects();
            self.release_sounds();
            if self.owner_is_living_player() {
                Messaging::say(Self::engine_destroyed());
            }
        } else if let Some(destroyed) =
            notification_as::<CollisionGroupDestroyedNotification>(notification)
        {
            let nozzles = self.nozzles.borrow().clone();
            for nozzle in nozzles {
                if nozzle.archetype_group == destroyed.group() {
                    Self::stop_nozzle(&nozzle);
                }
            }
            self.update_sound_offsets();
        } else if let Some(cruise) = notification_as::<CruiseStateNotification>(notification) {
            self.set_cruise_state(cruise.state());
        }

        crate::flight::client_equip_notify(self, notification);
    }
}
