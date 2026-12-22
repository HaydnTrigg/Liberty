use crate::common::FrameTiming;
use crate::common::SoundSource;
use liberty_audio::ArchetypeOptions;
use liberty_audio::AudioSourceRef;
use liberty_audio::ReverbSettings;
use liberty_audio::SoundArchetypeRef;
use liberty_audio::SoundManager;
use liberty_audio::SoundManagerOptions;
use liberty_audio::Vector3;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::profile::ProfileFile;
use liberty_platform::EaxEnvironment;
use liberty_platform::FloatConversion;
use liberty_platform::FrameClock;
use liberty_platform::Log;
use liberty_platform::clock;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_SOUND_MANAGER_CURRENT: RefCell<Option<Rc<ClientSoundManager>>> = RefCell::new(Default::default());
}

pub struct ClientSoundManager {
    pub this: Weak<Self>,
    audio: RefCell<SoundManager>,
    running: Cell<bool>,
    right_handed: Cell<bool>,
    active_sounds: RefCell<Vec<Rc<dyn SoundSource>>>,
}

impl ClientSoundManager {
    fn with_static_current<R>(f: impl FnOnce(&RefCell<Option<Rc<ClientSoundManager>>>) -> R) -> R {
        CLIENT_SOUND_MANAGER_CURRENT.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            audio: RefCell::new(SoundManager::new()),
            running: Cell::new(false),
            right_handed: Cell::new(false),
            active_sounds: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn current() -> Rc<ClientSoundManager> {
        Self::with_static_current(|cell| cell.borrow().clone())
            .expect("The client has no sound manager.")
    }
    pub fn set_current(value: Option<Rc<ClientSoundManager>>) {
        let previous = Self::with_static_current(|cell| cell.replace(value));
        drop(previous);
    }
    pub fn is_available() -> bool {
        Self::with_static_current(|cell| cell.borrow().is_some())
    }
    pub fn to_audio(value: Vector) -> Vector3 {
        Vector3::new(value.x, value.y, value.z)
    }
    fn to_vector(value: Vector3) -> Vector {
        Vector::new(value.x, value.y, value.z)
    }
    pub fn set_master_reverb(
        &self,
        environment: EaxEnvironment,
        volume: f32,
        decay: f32,
        damping: f32,
    ) {
        if self.running.get() {
            self.audio
                .borrow_mut()
                .set_master_reverb(&ReverbSettings::new(environment, volume, decay, damping));
        }
    }
    pub fn get_master_reverb(&self) -> (EaxEnvironment, f32, f32, f32) {
        let reverb = self.audio.borrow().master_reverb();
        (
            reverb.environment,
            reverb.volume,
            reverb.decay,
            reverb.damping,
        )
    }
    pub fn set_ear_orientation(&self, orientation: Matrix3) {
        let top = orientation.get_j();
        let front = orientation.get_k();
        self.set_ear_orientation_front_top(front, top);
    }
    fn set_ear_orientation_front_top(&self, front: Vector, top: Vector) {
        self.audio
            .borrow_mut()
            .set_ear_orientation(Self::to_audio(front), Self::to_audio(top));
    }
    pub fn set_ear_position(&self, position: Vector) {
        self.audio
            .borrow_mut()
            .set_ear_position(Self::to_audio(position));
    }
    pub fn set_ear_velocity(&self, velocity: Vector) {
        self.audio
            .borrow_mut()
            .set_ear_velocity(Self::to_audio(velocity));
    }
    pub fn set_ear_doppler_factor(&self, factor: f32) {
        self.audio.borrow_mut().set_doppler_factor(factor);
    }
    pub fn set_ear_rolloff_factor(&self, factor: f32) {
        self.audio.borrow_mut().set_rolloff_factor(factor);
    }
    pub fn get_ear_orientation(&self) -> Matrix3 {
        let (front, top) = self.get_ear_orientation_front_top();

        let right_handed = self.right_handed.get();
        let handedness = if right_handed { -1.0f32 } else { 1.0f32 };
        let ear_front = Vector::new(-front.x, -front.y, -front.z * handedness);
        let ear_top = Vector::new(top.x, top.y, top.z * handedness);
        let mut right = if right_handed {
            Vector::cross(ear_front, ear_top)
        } else {
            Vector::cross(ear_top, ear_front)
        };
        right.z *= handedness;
        let mut orientation = Matrix3::default();
        orientation.set_i(right);
        orientation.set_j(top);
        orientation.set_k(front);
        orientation
    }
    fn get_ear_orientation_front_top(&self) -> (Vector, Vector) {
        let (front, top, _, _) = self.audio.borrow().ear();
        (Self::to_vector(front), Self::to_vector(top))
    }
    pub fn get_ear_position(&self) -> Vector {
        Self::to_vector(self.audio.borrow().ear().2)
    }
    pub fn create_archetype(
        &self,
        contents: &[u8],
        name: &str,
        options: ArchetypeOptions,
    ) -> Option<SoundArchetypeRef> {
        if !self.running.get() {
            return None;
        }
        self.audio
            .borrow_mut()
            .create_archetype(contents, options, name)
    }
    pub fn destroy_archetype(&self, archetype: &SoundArchetypeRef) {
        self.audio.borrow_mut().destroy_archetype(archetype);
    }
    pub fn remove_active_sound(&self, sound: &Rc<dyn SoundSource>) {
        if self.running.get() {
            self.audio.borrow_mut().remove_sound(&sound.audio_source());
        }
        let mut removed = Vec::new();
        self.active_sounds.borrow_mut().retain(|listed| {
            let kept = !Rc::ptr_eq(listed, sound);
            if !kept {
                removed.push(listed.clone());
            }
            kept
        });
        for listed in removed {
            listed.release();
        }
    }
    pub fn set_active_sounds(&self, sounds: &[Rc<dyn SoundSource>]) {
        self.clear_active_sounds();
        if sounds.is_empty() {
            if self.running.get() {
                self.audio.borrow_mut().stop_all();
            }
            return;
        }
        for sound in sounds {
            self.active_sounds.borrow_mut().push(sound.clone());
            sound.add_ref();
        }
    }
    pub fn get_playing_sound_count(&self) -> u32 {
        if self.running.get() {
            self.audio.borrow().playing_count() as u32
        } else {
            0
        }
    }
    fn clear_active_sounds(&self) {
        let sounds = std::mem::take(&mut *self.active_sounds.borrow_mut());
        for sound in &sounds {
            sound.release();
        }
    }
    pub fn pause_sound(&self, sound: &Rc<dyn SoundSource>) {
        if self.running.get() {
            SoundManager::pause_sound(&sound.audio_source());
        }
    }
    pub fn resume_sound(&self, sound: &Rc<dyn SoundSource>) {
        if self.running.get() {
            SoundManager::resume_sound(&sound.audio_source());
        }
    }
    pub fn startup(&self) -> bool {
        if self.running.get() {
            return false;
        }

        let settings = Self::read_sound_options();
        self.right_handed.set(settings.right_handed);
        if !self.audio.borrow_mut().startup(&settings) {
            Log::warning("SoundManager: failed to start the audio engine.");
            return false;
        }
        self.running.set(true);
        true
    }
    pub fn shutdown(&self) {
        self.clear_active_sounds();
        if self.running.get() {
            self.running.set(false);
            let notifications = self.audio.borrow_mut().shutdown();
            notifications.notify();
        }
    }
    pub fn get_current_time_milliseconds(&self) -> u32 {
        if FrameClock::fixed_frame_seconds() > 0.0 {
            FloatConversion::double_to_long(FrameTiming::total_time() * 1000.0) as u32
        } else {
            clock::tick_count()
        }
    }
    pub fn update(&self) {
        if !self.running.get() {
            return;
        }
        let sounds: Vec<AudioSourceRef> = self
            .active_sounds
            .borrow()
            .iter()
            .map(|sound| sound.audio_source())
            .collect();
        let notifications = self
            .audio
            .borrow_mut()
            .update(&sounds, self.get_current_time_milliseconds());
        notifications.notify();
    }
    fn read_sound_options() -> SoundManagerOptions {
        let dacom = ProfileFile::dacom();
        let audio_properties = dacom.section("AudioProperties");
        let sound_manager = dacom.section("SoundManager");

        let use_eax = audio_properties.get_bool("useEAX", false);

        let reverb = ReverbSettings::new(
            EaxEnvironment(
                audio_properties.get_unsigned("reverbBaseEnvironment", EaxEnvironment::Generic.0),
            ),
            audio_properties.get_float("reverbMasterVolume", 0.0),
            audio_properties.get_float("reverbDecayTime", 0.1),
            audio_properties.get_float("reverbDamping", 1.0),
        );

        let algorithm = sound_manager
            .get_value("3D_SW_Algorithm")
            .unwrap_or_else(|| "LIGHT".to_string())
            .to_uppercase();

        SoundManagerOptions {
            use_eax,
            right_handed: sound_manager.get_bool("rightHandedCoordinates", true),
            three_d_by_default: algorithm != "NONE",
            max_channels: sound_manager.get_unsigned("maxSoundChannels", 0),
            never_set_start_position: sound_manager.get_unsigned("NEVER_SET_START_POS", 0) != 0,
            extra_debug_info: sound_manager.get_unsigned("DISPLAY_EXTRA_DEBUG_INFO", 0) != 0,
            max_pan: sound_manager.get_unsigned("max3DPan", 100) as f32,
            reverb,
        }
    }
}
