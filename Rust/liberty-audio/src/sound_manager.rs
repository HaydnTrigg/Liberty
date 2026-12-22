use std::rc::Rc;
use std::sync::Arc;

use indexmap::IndexMap;
use liberty_platform::{EaxEnvironment, Log};

use crate::interop::XAudio2Library;
use crate::{
    ArchetypeOptions, AudioEngine, AudioSourceRef, AudioStatistics, Positional, Reverb,
    ReverbSettings, SoundArchetype, SoundArchetypeRef, SoundCone, SoundInstance, SoundInstanceRef,
    SoundListener, SoundManagerOptions, SoundSourceState, Vector3,
};

const MIN_DISTANCE_LIMIT: f32 = 1.0;
const MAX_DISTANCE_LIMIT: f32 = 1000000000.0;
const MAX_LISTENER_DECAY_TIME: f32 = 100.0;
const MAX_FREQUENCY: u32 = 200000;

const DEFAULT_MAX_CHANNELS: u32 = 64;

const SECONDS_PER_MILLISECOND: f32 = 0.001;

pub struct SoundManager {
    archetypes: IndexMap<usize, SoundArchetypeRef>,
    play_list: Vec<SoundInstanceRef>,
    started: Vec<AudioSourceRef>,
    released: Vec<AudioSourceRef>,
    new_instances: Vec<SoundInstanceRef>,
    states: Vec<SoundSourceState>,
    engine: Option<Arc<AudioEngine>>,
    current_time: u32,

    eax_requested: bool,
    eax_enabled: bool,
    max_channels: u32,
    three_d_by_default: bool,
    never_set_start_position: bool,
    extra_debug_info: bool,
    max_pan: f32,
    handedness: i32,

    reverb: ReverbSettings,

    ear_front: Vector3,
    ear_top: Vector3,
    ear_position: Vector3,
    ear_velocity: Vector3,

    doppler_factor: f32,
    rolloff_factor: f32,
}

impl Default for SoundManager {
    fn default() -> SoundManager {
        SoundManager::new()
    }
}

fn instance_of(source: &AudioSourceRef) -> Option<SoundInstanceRef> {
    source.borrow().audio_source().instance.clone()
}

fn archetype_name(archetype: &Option<SoundArchetypeRef>) -> String {
    archetype
        .as_ref()
        .map(|archetype| archetype.borrow().name.clone())
        .unwrap_or_default()
}

impl SoundManager {
    pub fn new() -> SoundManager {
        SoundManager {
            archetypes: IndexMap::new(),
            play_list: Vec::new(),
            started: Vec::new(),
            released: Vec::new(),
            new_instances: Vec::new(),
            states: Vec::with_capacity(32),
            engine: None,
            current_time: 0,
            eax_requested: false,
            eax_enabled: false,
            max_channels: 0,
            three_d_by_default: true,
            never_set_start_position: false,
            extra_debug_info: false,
            max_pan: Positional::MAX_PAN_DECIBELS,
            handedness: 1,
            reverb: ReverbSettings::new(EaxEnvironment::Generic, 0.0, 0.0, 0.0),
            ear_front: Vector3::UNIT_Z,
            ear_top: Vector3::UNIT_Y,
            ear_position: Vector3::ZERO,
            ear_velocity: Vector3::ZERO,
            doppler_factor: 1.0,
            rolloff_factor: 1.0,
        }
    }

    pub fn doppler_factor(&self) -> f32 {
        self.doppler_factor
    }

    pub fn set_doppler_factor(&mut self, factor: f32) {
        self.doppler_factor = factor;
    }

    pub fn rolloff_factor(&self) -> f32 {
        self.rolloff_factor
    }

    pub fn set_rolloff_factor(&mut self, factor: f32) {
        self.rolloff_factor = factor;
    }

    pub fn playing_count(&self) -> i32 {
        self.play_list.len() as i32
    }

    pub fn startup(&mut self, options: &SoundManagerOptions) -> bool {
        if self.engine.is_some() {
            return false;
        }
        self.eax_requested = options.use_eax;
        if options.right_handed {
            self.handedness = -1;
        }
        self.reverb = options.reverb;
        self.three_d_by_default = options.three_d_by_default;
        self.max_channels = options.max_channels;
        self.never_set_start_position = options.never_set_start_position;
        self.extra_debug_info = options.extra_debug_info;
        self.max_pan = options.max_pan;

        self.engine = AudioEngine::current();
        if self.engine.is_none() {
            Log::warning("SoundManager: there is no audio engine.");
            return false;
        }

        if self.max_channels == 0 {
            self.max_channels = DEFAULT_MAX_CHANNELS;
        }
        let reverb = self.reverb;
        self.set_master_reverb(&reverb);
        self.report_options(options);
        true
    }

    pub fn shutdown(&mut self) -> SoundNotifications {
        self.stop_all();
        for archetype in self.archetypes.values() {
            archetype.borrow_mut().destroyed = true;
        }
        self.archetypes.clear();
        if self.eax_enabled {
            self.set_master_reverb(&ReverbSettings::ENGINE_DEFAULT);
        }
        self.engine = None;
        self.take_notifications()
    }

    pub fn create_archetype(
        &mut self,
        file: &[u8],
        options: ArchetypeOptions,
        name: &str,
    ) -> Option<SoundArchetypeRef> {
        let archetype = if self.engine.is_some() {
            SoundArchetype::create(file, options, self.three_d_by_default, name)
        } else {
            None
        };
        let Some(archetype) = archetype else {
            Log::warning(&format!("SoundMgr:Couldn't create archetype <{name}>."));
            AudioStatistics::add_archetype_failure();
            return None;
        };
        self.archetypes.insert(
            Rc::as_ptr(&archetype) as *const () as usize,
            archetype.clone(),
        );
        AudioStatistics::add_archetype();
        Some(archetype)
    }

    pub fn destroy_archetype(&mut self, archetype: &SoundArchetypeRef) {
        if self
            .archetypes
            .shift_remove(&(Rc::as_ptr(archetype) as *const () as usize))
            .is_none()
        {
            return;
        }
        archetype.borrow_mut().destroyed = true;
        let mut instance_index = self.play_list.len();
        while instance_index > 0 {
            instance_index -= 1;
            if instance_index >= self.play_list.len() {
                continue;
            }
            let instance = self.play_list[instance_index].clone();
            if Rc::ptr_eq(&instance.borrow().archetype, archetype) {
                self.drop_instance(&instance);
            }
        }
    }

    pub fn set_ear_orientation(&mut self, front: Vector3, top: Vector3) {
        self.ear_front = self.mirror(-front);
        self.ear_top = self.mirror(top);
    }

    pub fn set_ear_position(&mut self, position: Vector3) {
        self.ear_position = self.mirror(position);
    }

    pub fn set_ear_velocity(&mut self, velocity: Vector3) {
        self.ear_velocity = self.mirror(velocity);
    }

    pub fn ear(&self) -> (Vector3, Vector3, Vector3, Vector3) {
        (
            -self.mirror(self.ear_front),
            self.mirror(self.ear_top),
            self.mirror(self.ear_position),
            self.mirror(self.ear_velocity),
        )
    }

    pub fn set_master_reverb(&mut self, settings: &ReverbSettings) -> bool {
        let Some(engine) = &self.engine else {
            return false;
        };
        self.reverb = ReverbSettings::new(
            if settings.environment.0 <= EaxEnvironment::Psychotic.0 {
                settings.environment
            } else {
                EaxEnvironment::Generic
            },
            settings.volume.clamp(0.0, 1.0),
            settings
                .decay
                .clamp(Reverb::MIN_DECAY_TIME, MAX_LISTENER_DECAY_TIME),
            settings.damping.clamp(0.0, Reverb::MAX_DAMPING),
        );
        if self.eax_requested && engine.set_reverb(&self.reverb) {
            self.eax_enabled = true;
            return true;
        }
        false
    }

    pub fn master_reverb(&self) -> ReverbSettings {
        self.reverb
    }

    pub fn remove_sound(&mut self, source: &AudioSourceRef) {
        if let Some(instance) = instance_of(source) {
            self.drop_instance(&instance);
        }
    }

    pub fn stop_all(&mut self) {
        let mut index = self.play_list.len();
        while index > 0 {
            index -= 1;
            if index >= self.play_list.len() {
                continue;
            }
            let instance = self.play_list[index].clone();
            self.drop_instance(&instance);
        }
    }

    pub fn pause_sound(source: &AudioSourceRef) {
        if let Some(instance) = instance_of(source) {
            instance.borrow().voice.stop();
        }
    }

    pub fn resume_sound(source: &AudioSourceRef) {
        if let Some(instance) = instance_of(source) {
            instance.borrow().voice.start();
        }
    }

    pub fn update(&mut self, audio_sources: &[AudioSourceRef], now: u32) -> SoundNotifications {
        self.current_time = now;
        let mut sources = std::mem::take(&mut self.states);
        sources.clear();
        for audio_source in audio_sources {
            let mut state = SoundSourceState::new(audio_source.clone());
            audio_source.borrow_mut().describe(&mut state);
            sources.push(state);
        }

        for instance in &self.play_list {
            instance.borrow_mut().source_index = -1;
        }
        for (list_index, sound) in sources.iter_mut().enumerate() {
            if sound
                .archetype
                .as_ref()
                .is_some_and(|archetype| archetype.borrow().destroyed)
            {
                sound.archetype = None;
            }
            if let Some(instance) = instance_of(&sound.source) {
                let mut instance = instance.borrow_mut();
                if instance.source_index < 0 {
                    instance.source_index = list_index as i32;
                }
            }
        }
        let mut index = self.play_list.len();
        while index > 0 {
            index -= 1;
            if index >= self.play_list.len() {
                continue;
            }
            let instance = self.play_list[index].clone();
            if instance.borrow().source_index < 0 {
                self.drop_instance(&instance);
            }
        }

        let mut new_instances = std::mem::take(&mut self.new_instances);
        new_instances.clear();
        let mut playing: u32 = 0;
        for (list_index, sound) in sources.iter().enumerate() {
            let existing = instance_of(&sound.source);
            if playing < self.max_channels && sound.is_on && self.need_to_play(sound) {
                if let Some(existing) = existing {
                    self.locate(&existing, sound);
                    if self.in_range(&existing, sound) {
                        playing += 1;
                    } else {
                        self.drop_instance(&existing);
                    }
                } else if self.is_audible(sound)
                    && let Some(instance) = self.create_instance(sound)
                {
                    instance.borrow_mut().source_index = list_index as i32;
                    playing += 1;
                    new_instances.push(instance.clone());
                    sound.source.borrow_mut().audio_source_mut().instance = Some(instance);
                    self.started.push(sound.source.clone());
                }
            } else if let Some(existing) = existing {
                self.drop_instance(&existing);
                if self.extra_debug_info {
                    let name = archetype_name(&sound.archetype);
                    Log::notice(&if playing < self.max_channels {
                        format!(
                            "Had to stop instance of arch {name} because it is no longer playing."
                        )
                    } else {
                        format!(
                            "Had to stop instance of arch {name} because max channels was exceeded."
                        )
                    });
                }
            } else if self.extra_debug_info {
                let name = archetype_name(&sound.archetype);
                Log::notice(&if playing < self.max_channels {
                    format!("Ignoring instance of arch {name} because it is no longer playing.")
                } else {
                    format!("Ignoring instance of arch {name} because max channels was exceeded.")
                });
            }
        }
        self.play_list.extend(new_instances.iter().cloned());

        let listener = SoundListener {
            front: self.ear_front,
            top: self.ear_top,
            position: self.ear_position,
            velocity: self.ear_velocity,
            doppler_factor: self.doppler_factor,
            rolloff_factor: self.rolloff_factor,
        };
        new_instances.clear();
        self.new_instances = new_instances;
        let play_list = self.play_list.clone();
        for instance in &play_list {
            let source_index = instance.borrow().source_index as usize;
            self.apply_parameters(instance, &sources[source_index], &listener);
        }

        for instance in &play_list {
            let source_index = instance.borrow().source_index as usize;
            let sound = &sources[source_index];
            let looping = sound.is_looping;
            let mut begin_sample = 0;
            if !self.update_position(instance, sound, &mut begin_sample) {
                continue;
            }
            if SoundManager::play(instance, begin_sample, looping) {
                instance.borrow_mut().playing = true;
            } else {
                Log::warning(&format!(
                    "SoundMgr:Couldn't start an instance of archetype {}.",
                    archetype_name(&sound.archetype)
                ));
                AudioStatistics::add_voice_failure();
            }
        }
        self.states = sources;
        self.take_notifications()
    }

    fn take_notifications(&mut self) -> SoundNotifications {
        SoundNotifications {
            released: std::mem::take(&mut self.released),
            started: std::mem::take(&mut self.started),
        }
    }

    fn mirror(&self, vector: Vector3) -> Vector3 {
        Vector3 {
            z: vector.z * self.handedness as f32,
            ..vector
        }
    }

    fn drop_instance(&mut self, instance: &SoundInstanceRef) {
        if let Some(position) = self
            .play_list
            .iter()
            .position(|listed| Rc::ptr_eq(listed, instance))
        {
            self.play_list.remove(position);
        }
        let source = instance.borrow().source.clone();
        source.borrow_mut().audio_source_mut().instance = None;
        instance.borrow_mut().dispose();
        self.released.push(source);
    }

    fn finished(&self, sound: &SoundSourceState) -> bool {
        if sound.is_looping {
            return false;
        }
        let Some(archetype) = &sound.archetype else {
            return true;
        };
        let archetype = archetype.borrow();
        self.current_time
            > archetype
                .duration(if archetype.has_frequency_control() {
                    sound.pitch
                } else {
                    0.0
                })
                .wrapping_add(sound.start_time)
    }

    fn need_to_play(&self, sound: &SoundSourceState) -> bool {
        !self.finished(sound) && self.current_time >= sound.start_time
    }

    fn locate(&self, instance: &SoundInstanceRef, sound: &SoundSourceState) {
        if sound.is_3d {
            let mut instance = instance.borrow_mut();
            instance.emitter.position = self.mirror(sound.position);
            instance.emitter.max_distance = sound.max_distance;
            instance.emitter.min_distance = sound.min_distance;
        }
    }

    fn in_range(&self, instance: &SoundInstanceRef, sound: &SoundSourceState) -> bool {
        let instance = instance.borrow();
        !sound.is_3d
            || !instance.archetype.borrow().mutes_at_max_distance()
            || (instance.emitter.position - self.ear_position).length_squared()
                < instance.emitter.max_distance * instance.emitter.max_distance
    }

    fn is_audible(&self, sound: &SoundSourceState) -> bool {
        if !sound.is_3d {
            return true;
        }
        let Some(archetype) = &sound.archetype else {
            return false;
        };
        if !archetype.borrow().options().mutes_at_max_distance {
            return true;
        }
        (self.mirror(sound.position) - self.ear_position).length_squared()
            < sound.max_distance * sound.max_distance
    }

    fn create_instance(&self, sound: &SoundSourceState) -> Option<SoundInstanceRef> {
        if let (Some(archetype), Some(engine)) = (&sound.archetype, &self.engine) {
            let (channels, rate, bits) = {
                let archetype = archetype.borrow();
                (
                    archetype.channels(),
                    archetype.samples_per_second(),
                    archetype.bits_per_sample(),
                )
            };
            if let Some(voice) = engine.create_voice(channels, rate, bits) {
                let instance: SoundInstanceRef = Rc::new(std::cell::RefCell::new(
                    SoundInstance::new(sound.source.clone(), archetype.clone(), voice),
                ));
                self.locate(&instance, sound);
                return Some(instance);
            }
            Log::warning(&format!(
                "SoundMgr:Couldn't create a voice for archetype {}.",
                archetype_name(&sound.archetype)
            ));
            AudioStatistics::add_voice_failure();
        }
        if sound.archetype.is_some() {
            Log::warning(&format!(
                "SoundMgr:Couldn't create an instance of archetype {}.",
                archetype_name(&sound.archetype)
            ));
        }
        None
    }

    fn apply_parameters(
        &self,
        instance: &SoundInstanceRef,
        sound: &SoundSourceState,
        listener: &SoundListener,
    ) {
        let mut instance = instance.borrow_mut();
        let instance = &mut *instance;
        let (instance_is_3d, instance_is_pan, instance_frequency_control, instance_rate) = {
            let archetype = instance.archetype.borrow();
            (
                archetype.is_3d(),
                archetype.is_pan(),
                archetype.has_frequency_control(),
                archetype.samples_per_second(),
            )
        };
        let mut attenuation = sound.attenuation;
        let mut positioned = false;

        if sound.is_3d {
            if instance_is_3d {
                positioned = true;
                let emitter = &mut instance.emitter;
                let cone: SoundCone = sound.cone;
                emitter.cone_inside_angle = cone.inside.min(SoundCone::FULL_ANGLE);
                emitter.cone_outside_angle = cone.outside.min(SoundCone::FULL_ANGLE);
                emitter.cone_orientation = self.mirror(cone.orientation);
                emitter.cone_outside_volume = cone.outside_attenuation;
                emitter.velocity = self.mirror(sound.velocity);
                emitter.min_distance = emitter
                    .min_distance
                    .clamp(MIN_DISTANCE_LIMIT, MAX_DISTANCE_LIMIT);
                emitter.max_distance = emitter
                    .max_distance
                    .clamp(MIN_DISTANCE_LIMIT, MAX_DISTANCE_LIMIT);
            } else {
                let offset = instance.emitter.position - self.ear_position;
                let distance_squared = offset.length_squared();
                let distance = distance_squared.sqrt();
                let min_distance = instance.emitter.min_distance;
                if distance_squared > min_distance * min_distance {
                    attenuation += (10.0
                        * ((min_distance
                            / ((distance - min_distance) * self.rolloff_factor + min_distance))
                            as f64)
                            .log10()) as f32;
                }
                if instance_is_pan && distance > 0.0 {
                    let right = Vector3::cross(self.ear_top, self.ear_front);
                    instance.pan = Vector3::dot(offset / distance, right) * self.max_pan;
                }
            }
        } else if instance_is_pan {
            instance.pan = sound.pan;
        }

        if let Some(archetype) = &sound.archetype {
            let archetype = archetype.borrow();
            if instance_frequency_control {
                let mut frequency = (SoundArchetype::pitch_factor(sound.pitch)
                    * archetype.samples_per_second() as f64)
                    as u32;
                frequency = frequency.clamp(SoundArchetype::MIN_FREQUENCY, MAX_FREQUENCY);
                instance.frequency_ratio = frequency as f32 / instance_rate as f32;
            }
            instance
                .voice
                .set_volume(archetype.base_attenuation() + attenuation);
        }

        if positioned {
            let emitter = instance.emitter;
            let frequency_ratio = instance.frequency_ratio;
            instance
                .voice
                .apply_3d(listener, &emitter, frequency_ratio, self.eax_enabled);
        } else {
            instance.voice.set_frequency_ratio(instance.frequency_ratio);
            let pan = if instance_is_pan { instance.pan } else { 0.0 };
            instance.voice.set_pan(pan);
        }
    }

    fn update_position(
        &self,
        instance: &SoundInstanceRef,
        sound: &SoundSourceState,
        begin_sample: &mut u32,
    ) -> bool {
        *begin_sample = 0;
        let mut instance = instance.borrow_mut();
        let playing = instance.playing;
        if playing && instance.start_time == sound.start_time {
            return false;
        }
        instance.start_time = sound.start_time;

        if self.never_set_start_position {
            return !playing;
        }
        let Some(archetype) = &sound.archetype else {
            return false;
        };
        let archetype = archetype.borrow();

        let (instance_frequency_control, instance_sample_count) = {
            let own = instance.archetype.borrow();
            (own.has_frequency_control(), own.sample_count())
        };
        let mut milliseconds = self.current_time.wrapping_sub(sound.start_time);
        if instance_frequency_control {
            milliseconds = (milliseconds as f64 * SoundArchetype::pitch_factor(sound.pitch)) as u32;
        }

        let mut offset = (milliseconds as f64
            * SECONDS_PER_MILLISECOND as f64
            * archetype.samples_per_second() as f64) as u32;
        if sound.is_looping {
            offset %= archetype.sample_count() as u32;
        }

        let starts = (offset as i64) < archetype.sample_count() as i64
            && (offset as i64) < instance_sample_count as i64;
        if starts && self.extra_debug_info && !sound.is_looping {
            Log::notice(&format!(
                "Setting start offset {} for non-looping instance of {}.",
                offset as i64 * archetype.frame_bytes() as i64,
                archetype.name()
            ));
        }
        *begin_sample = offset;
        starts
    }

    fn play(instance: &SoundInstanceRef, begin_sample: u32, looping: bool) -> bool {
        let mut instance = instance.borrow_mut();
        let instance = &mut *instance;
        let archetype = instance.archetype.borrow();
        let voice = &mut instance.voice;
        voice.stop();
        voice.flush();
        let samples = archetype.samples().clone();
        let submitted = if looping {
            voice.submit(
                &samples,
                samples.len() as i32,
                false,
                begin_sample,
                archetype.sample_count() as u32,
                XAudio2Library::LOOP_INFINITE,
            )
        } else {
            voice.submit(&samples, samples.len() as i32, true, begin_sample, 0, 0)
        };
        if !submitted {
            return false;
        }
        voice.start();
        true
    }

    fn report_options(&self, options: &SoundManagerOptions) {
        if options.right_handed {
            Log::notice("SoundMgr:Using Right Handed Coordinates.");
        }
        if self.never_set_start_position {
            Log::notice("SoundMgr:Offsetting start times disabled.");
        }
        if self.extra_debug_info {
            Log::notice("SoundMgr:Extra debug info enabled.");
        }
        Log::notice(&format!(
            "SoundMgr:EAX {}.",
            if self.eax_enabled {
                "ENABLED"
            } else {
                "DISABLED"
            }
        ));
        Log::notice(&format!(
            "SoundMgr:Max channels set to {}.",
            self.max_channels
        ));
    }
}

#[must_use]
pub struct SoundNotifications {
    released: Vec<AudioSourceRef>,
    started: Vec<AudioSourceRef>,
}

impl SoundNotifications {
    pub fn notify(self) {
        for source in &self.released {
            source.borrow().instance_released();
        }
        for source in &self.started {
            source.borrow().instance_started();
        }
    }
}
