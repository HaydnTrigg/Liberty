use crate::AudioSourceAdapter;
use crate::ClientConfig;
use crate::ConfigOption;
use crate::PerformanceOptions;
use crate::PerformanceOptionsEnumOptionType;
use crate::audio::ClientSoundManager;
use crate::audio::ClientStreamer;
use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::EngineCameraBase;
use crate::common::PlayOptions;
use crate::common::Required;
use crate::common::SoundClass;
use crate::common::SoundViewMode;
use liberty_audio::AudioSourceRef;
use liberty_audio::AudioStreamRef;
use liberty_audio::Positional;
use liberty_audio::SoundArchetype;
use liberty_audio::SoundCone;
use liberty_audio::SoundSourceState;
use liberty_audio::StreamStatus;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::DestroyedHandler;
use liberty_engine::scene::EngineInstance;
use liberty_files::ini::IniReader;
use liberty_game::LinkedList;
use liberty_game::LinkedListNode;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::GameObjectSlotTrait;
use liberty_game::common::IdString;
use liberty_platform::FloatConversion;
use liberty_platform::ListSort;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::OnceCell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub type SoundSourceNode = LinkedListNode<Rc<dyn SoundSource>>;

thread_local! {
    static SOUND_DUCKING_COMM_DOWN_BY: Cell<f32> = const { Cell::new(-6.0) };
    static SOUND_DUCKING_COMM_DOWN_TIME: Cell<f32> = const { Cell::new(0.25) };
    static SOUND_DUCKING_COMM_UP_TIME: Cell<f32> = const { Cell::new(0.25) };
    static SOUND_SPACEFLIGHT_DIALOGUE_PAN_RANGE: Cell<f32> = const { Cell::new(90.0) };
    static SOUND_SPACEFLIGHT_DIALOGUE_PAN_FACTOR: Cell<f32> = const { Cell::new(20.0) };
    static SOUND_EAR: Cell<Vector> = Cell::new(Default::default());
    static SOUND_MUSIC_FADE_TIME: Cell<f32> = const { Cell::new(3.0) };
    static SOUND_CROSS_FADE_SILENCE: Cell<f32> = const { Cell::new(-96.0) };
    static SOUND_DUCKING_RTC_DOWN_BY: Cell<f32> = const { Cell::new(-10.0) };
    static SOUND_DUCKING_RTC_DOWN_TIME: Cell<f32> = const { Cell::new(0.25) };
    static SOUND_DUCKING_SPACEFLIGHT_DOWN_BY: Cell<f32> = const { Cell::new(-6.0) };
    static SOUND_DUCKING_SPACEFLIGHT_DOWN_TIME: Cell<f32> = const { Cell::new(0.2) };
    static SOUND_DUCKING_SPACEFLIGHT_UP_TIME: Cell<f32> = const { Cell::new(0.75) };
    static SOUND_COCKPIT_ATTENUATION: Cell<f32> = Cell::new(Default::default());
    static SOUND_DUCK_TIME_LEFT: Cell<f32> = const { Cell::new(-1.0) };
    static SOUND_DUCK_TARGET: Cell<f32> = Cell::new(Default::default());
    static SOUND_DUCK_LEVEL: Cell<f32> = Cell::new(Default::default());
    static SOUND_DUCK_COUNT: Cell<i32> = Cell::new(Default::default());
    static SOUND_VIEW_MODE: Cell<SoundViewMode> = Cell::new(Default::default());
    static SOUND_MUSIC: RefCell<Option<Rc<SoundStreamedSource>>> = RefCell::new(Default::default());
    static SOUND_AMBIENCE: RefCell<Option<Rc<SoundStreamedSource>>> = RefCell::new(Default::default());
    static SOUND_SOURCE_COUNT: Cell<i32> = Cell::new(Default::default());
    static SOUND_MUSIC_VOLUME: Cell<f32> = Cell::new(Default::default());
    static SOUND_AMBIENCE_VOLUME: Cell<f32> = Cell::new(Default::default());
    static SOUND_EFFECTS_VOLUME: Cell<f32> = Cell::new(Default::default());
    static SOUND_MASTER_VOLUME: Cell<f32> = Cell::new(Default::default());
    static SOUND_INTERFACE_VOLUME: Cell<f32> = Cell::new(Default::default());
    static SOUND_VOICE_VOLUME: Cell<f32> = Cell::new(Default::default());
    static SOUND_SOUNDS: RefCell<LinkedList<Rc<dyn SoundSource>>> = RefCell::new(Default::default());
    static SOUND_ACTIVE_SOUNDS: RefCell<Vec<Rc<dyn SoundSource>>> = RefCell::new(Default::default());
}

pub struct Sound;

impl Sound {
    pub fn ducking_comm_down_by() -> f32 {
        SOUND_DUCKING_COMM_DOWN_BY.with(Cell::get)
    }
    pub fn set_ducking_comm_down_by(value: f32) {
        SOUND_DUCKING_COMM_DOWN_BY.with(|cell| cell.set(value));
    }
    pub fn ducking_comm_down_time() -> f32 {
        SOUND_DUCKING_COMM_DOWN_TIME.with(Cell::get)
    }
    pub fn set_ducking_comm_down_time(value: f32) {
        SOUND_DUCKING_COMM_DOWN_TIME.with(|cell| cell.set(value));
    }
    pub fn ducking_comm_up_time() -> f32 {
        SOUND_DUCKING_COMM_UP_TIME.with(Cell::get)
    }
    pub fn set_ducking_comm_up_time(value: f32) {
        SOUND_DUCKING_COMM_UP_TIME.with(|cell| cell.set(value));
    }
    pub fn spaceflight_dialogue_pan_range() -> f32 {
        SOUND_SPACEFLIGHT_DIALOGUE_PAN_RANGE.with(Cell::get)
    }
    pub fn set_spaceflight_dialogue_pan_range(value: f32) {
        SOUND_SPACEFLIGHT_DIALOGUE_PAN_RANGE.with(|cell| cell.set(value));
    }
    pub fn spaceflight_dialogue_pan_factor() -> f32 {
        SOUND_SPACEFLIGHT_DIALOGUE_PAN_FACTOR.with(Cell::get)
    }
    pub fn set_spaceflight_dialogue_pan_factor(value: f32) {
        SOUND_SPACEFLIGHT_DIALOGUE_PAN_FACTOR.with(|cell| cell.set(value));
    }
    pub fn ear() -> Vector {
        SOUND_EAR.with(Cell::get)
    }
    pub fn set_ear(value: Vector) {
        SOUND_EAR.with(|cell| cell.set(value));
    }
    pub const SILENCE: f32 = -96.0;
    pub const INAUDIBLE: f32 = -1.0e10;
    pub const MAX_ACTIVE_SOUNDS: u32 = 128;
    pub const MIN_ACTIVE_SOUNDS: i32 = 8;
    pub const DEFAULT_FADE: f32 = 100000000.0;
    pub const MAX_PRIORITY: f32 = f32::MAX;
    pub const FLAT_PRIORITY: f32 = 100.0;
    pub fn music_fade_time() -> f32 {
        SOUND_MUSIC_FADE_TIME.with(Cell::get)
    }
    pub fn set_music_fade_time(value: f32) {
        SOUND_MUSIC_FADE_TIME.with(|cell| cell.set(value));
    }
    pub fn cross_fade_silence() -> f32 {
        SOUND_CROSS_FADE_SILENCE.with(Cell::get)
    }
    pub fn set_cross_fade_silence(value: f32) {
        SOUND_CROSS_FADE_SILENCE.with(|cell| cell.set(value));
    }
    pub fn ducking_rtc_down_by() -> f32 {
        SOUND_DUCKING_RTC_DOWN_BY.with(Cell::get)
    }
    pub fn set_ducking_rtc_down_by(value: f32) {
        SOUND_DUCKING_RTC_DOWN_BY.with(|cell| cell.set(value));
    }
    pub fn ducking_rtc_down_time() -> f32 {
        SOUND_DUCKING_RTC_DOWN_TIME.with(Cell::get)
    }
    pub fn set_ducking_rtc_down_time(value: f32) {
        SOUND_DUCKING_RTC_DOWN_TIME.with(|cell| cell.set(value));
    }
    pub fn ducking_spaceflight_down_by() -> f32 {
        SOUND_DUCKING_SPACEFLIGHT_DOWN_BY.with(Cell::get)
    }
    pub fn set_ducking_spaceflight_down_by(value: f32) {
        SOUND_DUCKING_SPACEFLIGHT_DOWN_BY.with(|cell| cell.set(value));
    }
    pub fn ducking_spaceflight_down_time() -> f32 {
        SOUND_DUCKING_SPACEFLIGHT_DOWN_TIME.with(Cell::get)
    }
    pub fn set_ducking_spaceflight_down_time(value: f32) {
        SOUND_DUCKING_SPACEFLIGHT_DOWN_TIME.with(|cell| cell.set(value));
    }
    pub fn ducking_spaceflight_up_time() -> f32 {
        SOUND_DUCKING_SPACEFLIGHT_UP_TIME.with(Cell::get)
    }
    pub fn set_ducking_spaceflight_up_time(value: f32) {
        SOUND_DUCKING_SPACEFLIGHT_UP_TIME.with(|cell| cell.set(value));
    }
    pub fn cockpit_attenuation() -> f32 {
        SOUND_COCKPIT_ATTENUATION.with(Cell::get)
    }
    pub fn set_cockpit_attenuation(value: f32) {
        SOUND_COCKPIT_ATTENUATION.with(|cell| cell.set(value));
    }
    pub fn duck_time_left() -> f32 {
        SOUND_DUCK_TIME_LEFT.with(Cell::get)
    }
    pub fn set_duck_time_left(value: f32) {
        SOUND_DUCK_TIME_LEFT.with(|cell| cell.set(value));
    }
    pub fn duck_target() -> f32 {
        SOUND_DUCK_TARGET.with(Cell::get)
    }
    pub fn set_duck_target(value: f32) {
        SOUND_DUCK_TARGET.with(|cell| cell.set(value));
    }
    pub fn duck_level() -> f32 {
        SOUND_DUCK_LEVEL.with(Cell::get)
    }
    pub fn set_duck_level(value: f32) {
        SOUND_DUCK_LEVEL.with(|cell| cell.set(value));
    }
    pub fn duck_count() -> i32 {
        SOUND_DUCK_COUNT.with(Cell::get)
    }
    pub fn set_duck_count(value: i32) {
        SOUND_DUCK_COUNT.with(|cell| cell.set(value));
    }
    pub fn static_view_mode() -> SoundViewMode {
        SOUND_VIEW_MODE.with(Cell::get)
    }
    pub fn set_static_view_mode(value: SoundViewMode) {
        SOUND_VIEW_MODE.with(|cell| cell.set(value));
    }
    pub fn with_music<R>(f: impl FnOnce(&RefCell<Option<Rc<SoundStreamedSource>>>) -> R) -> R {
        SOUND_MUSIC.with(f)
    }
    pub fn with_ambience<R>(f: impl FnOnce(&RefCell<Option<Rc<SoundStreamedSource>>>) -> R) -> R {
        SOUND_AMBIENCE.with(f)
    }
    pub fn source_count() -> i32 {
        SOUND_SOURCE_COUNT.with(Cell::get)
    }
    pub fn set_source_count(value: i32) {
        SOUND_SOURCE_COUNT.with(|cell| cell.set(value));
    }
    pub fn static_music_volume() -> f32 {
        SOUND_MUSIC_VOLUME.with(Cell::get)
    }
    pub fn set_static_music_volume(value: f32) {
        SOUND_MUSIC_VOLUME.with(|cell| cell.set(value));
    }
    pub fn static_ambience_volume() -> f32 {
        SOUND_AMBIENCE_VOLUME.with(Cell::get)
    }
    pub fn set_static_ambience_volume(value: f32) {
        SOUND_AMBIENCE_VOLUME.with(|cell| cell.set(value));
    }
    pub fn static_effects_volume() -> f32 {
        SOUND_EFFECTS_VOLUME.with(Cell::get)
    }
    pub fn static_master_volume() -> f32 {
        SOUND_MASTER_VOLUME.with(Cell::get)
    }
    pub fn set_static_master_volume(value: f32) {
        SOUND_MASTER_VOLUME.with(|cell| cell.set(value));
    }
    pub fn set_static_effects_volume(value: f32) {
        SOUND_EFFECTS_VOLUME.with(|cell| cell.set(value));
    }
    pub fn static_interface_volume() -> f32 {
        SOUND_INTERFACE_VOLUME.with(Cell::get)
    }
    pub fn set_static_interface_volume(value: f32) {
        SOUND_INTERFACE_VOLUME.with(|cell| cell.set(value));
    }
    pub fn static_voice_volume() -> f32 {
        SOUND_VOICE_VOLUME.with(Cell::get)
    }
    pub fn set_static_voice_volume(value: f32) {
        SOUND_VOICE_VOLUME.with(|cell| cell.set(value));
    }
    pub fn with_sounds<R>(f: impl FnOnce(&RefCell<LinkedList<Rc<dyn SoundSource>>>) -> R) -> R {
        SOUND_SOUNDS.with(f)
    }
    pub fn with_active_sounds<R>(f: impl FnOnce(&RefCell<Vec<Rc<dyn SoundSource>>>) -> R) -> R {
        SOUND_ACTIVE_SOUNDS.with(f)
    }
    fn sources() -> Vec<Rc<dyn SoundSource>> {
        Self::with_sounds(|sounds| sounds.borrow().values())
    }
    pub fn fade_step(
        level: f32,
        target: f32,
        seconds: f32,
        time_left: &mut f32,
        result: &mut f32,
    ) -> bool {
        if *time_left < 0.0 {
            return false;
        }

        *time_left -= seconds;
        if *time_left <= 0.0 {
            *time_left = -1.0;
            *result = target;
            return true;
        }

        let level_power = (level * 0.23025851f32).exp();
        let target_power = (target * 0.23025851f32).exp();
        let power = level_power + (target_power - level_power) * (seconds / (*time_left + seconds));
        if power <= 2.51189e-10f32 {
            *result = Sound::SILENCE;
            return true;
        }

        *result = (10.0 * f64::from(power).log10()) as f32;
        true
    }
    pub fn add_archetype_reference(nickname: IdString) {
        if !nickname.is_empty()
            && let Some(sound) = ArchetypeClientIniSound::find(nickname)
        {
            sound.add_ref();
        }
    }
    pub fn release_archetype(nickname: IdString) {
        if !nickname.is_empty()
            && let Some(sound) = ArchetypeClientIniSound::find(nickname)
        {
            sound.release();
        }
    }
    pub fn read_config(file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("CFG") {
                continue;
            }

            while ini.read_value() {
                if ini.is_value("COCKPIT_ATTENUATION") {
                    Sound::set_cockpit_attenuation(ini.get_float(0));
                } else if ini.is_value("ducking_rtc_down_by") {
                    Sound::set_ducking_rtc_down_by(ini.get_float(0));
                } else if ini.is_value("ducking_rtc_down_time") {
                    Sound::set_ducking_rtc_down_time(ini.get_float(0));
                } else if ini.is_value("ducking_spaceflight_down_by") {
                    Sound::set_ducking_spaceflight_down_by(ini.get_float(0));
                } else if ini.is_value("ducking_spaceflight_down_time") {
                    Sound::set_ducking_spaceflight_down_time(ini.get_float(0));
                } else if ini.is_value("ducking_spaceflight_up_time") {
                    Sound::set_ducking_spaceflight_up_time(ini.get_float(0));
                } else if ini.is_value("ducking_comm_down_by") {
                    Sound::set_ducking_comm_down_by(ini.get_float(0));
                } else if ini.is_value("ducking_comm_down_time") {
                    Sound::set_ducking_comm_down_time(ini.get_float(0));
                } else if ini.is_value("ducking_comm_up_time") {
                    Sound::set_ducking_comm_up_time(ini.get_float(0));
                } else if ini.is_value("music_fade_time") {
                    Sound::set_music_fade_time(ini.get_float(0));
                } else if ini.is_value("cross_fade_silence") {
                    Sound::set_cross_fade_silence(ini.get_float(0));
                } else if ini.is_value("spaceflight_dialogue_pan_range") {
                    Sound::set_spaceflight_dialogue_pan_range(ini.get_float(0));
                } else if ini.is_value("spaceflight_dialogue_pan_factor") {
                    Sound::set_spaceflight_dialogue_pan_factor(ini.get_float(0));
                } else if ini.is_value("ear_doppler_factor") {
                    if ClientSoundManager::is_available() {
                        ClientSoundManager::current().set_ear_doppler_factor(ini.get_float(0));
                    }
                } else if ini.is_value("ear_rolloff_factor") && ClientSoundManager::is_available() {
                    ClientSoundManager::current().set_ear_rolloff_factor(ini.get_float(0));
                }
            }
        }
    }
    pub fn count_playing(sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>) -> i32 {
        let mut count = 0i32;
        for source in Self::sources() {
            if same_sound(
                source.sound_source_base().sound_archetype.borrow().as_ref(),
                sound,
            ) {
                count += 1;
            }
        }

        count
    }
    pub fn set_view_mode(mode: SoundViewMode) {
        Sound::set_static_view_mode(mode);
    }
    pub fn update_all(camera: Option<&Rc<dyn IRenderCamera>>, seconds: f32) {
        Self::with_active_sounds(|active_sounds| active_sounds.borrow_mut().clear());
        let mut duck_time_left = Sound::duck_time_left();
        let mut duck_level = Sound::duck_level();
        Self::fade_step(
            Sound::duck_level(),
            Sound::duck_target(),
            seconds,
            &mut duck_time_left,
            &mut duck_level,
        );
        Sound::set_duck_time_left(duck_time_left);
        Sound::set_duck_level(duck_level);

        if let Some(camera) = camera {
            Self::set_ear(camera.position());
            if ClientSoundManager::is_available() {
                ClientSoundManager::current().set_ear_orientation(camera.orientation());
                ClientSoundManager::current().set_ear_position(Self::ear());
                if let Some(current) = EngineCameraBase::current_engine_camera() {
                    let velocity = current.get_velocity();
                    ClientSoundManager::current().set_ear_velocity(velocity);
                }
            }
        } else if ClientSoundManager::is_available() {
            Self::set_ear(ClientSoundManager::current().get_ear_position());
        }

        let mut max_sounds = Sound::MAX_ACTIVE_SOUNDS as i32;
        if ClientConfig::is_option_on(ConfigOption::Audio) {
            let count = PerformanceOptions::max_submitted_sounds();
            max_sounds = (if count < Sound::MAX_ACTIVE_SOUNDS as i32 {
                count as u32
            } else {
                Sound::MAX_ACTIVE_SOUNDS
            }) as i32;
            if max_sounds < Sound::MIN_ACTIVE_SOUNDS {
                max_sounds = Sound::MIN_ACTIVE_SOUNDS;
            }
        }

        let mut node = Self::with_sounds(|sounds| sounds.borrow().last());
        while let Some(current) = node {
            let source = current.value();
            node = current.previous();
            if !source.is_paused()
                && source.update_frame(Self::ear(), seconds)
                && source.sound_source_base().managed
            {
                let active_count =
                    Self::with_active_sounds(|active_sounds| active_sounds.borrow().len());
                if source.sound_source_base().priority.get() != Sound::MAX_PRIORITY
                    && (active_count as u32) < Sound::MAX_ACTIVE_SOUNDS
                {
                    Self::with_active_sounds(|active_sounds| {
                        active_sounds.borrow_mut().push(source)
                    });
                } else if !source.sound_source_base().started.get() {
                    source.start();
                }
            }
        }

        if ClientSoundManager::is_available() {
            let mut active_sounds = Self::with_active_sounds(|active_sounds| {
                std::mem::take(&mut *active_sounds.borrow_mut())
            });
            ListSort::sort_as_visual_cpp(&mut active_sounds, |first, second| {
                first.sound_source_base().priority.get() > second.sound_source_base().priority.get()
            });

            if active_sounds.len() as i32 > max_sounds {
                active_sounds.truncate(max_sounds as usize);
            }
            Self::with_active_sounds(|cell| *cell.borrow_mut() = active_sounds.clone());

            for source in &active_sounds {
                if !source.sound_source_base().started.get() {
                    source.start();
                }
            }

            ClientSoundManager::current().set_active_sounds(&active_sounds);
            ClientSoundManager::current().update();
        }

        let mut node = Self::with_sounds(|sounds| sounds.borrow().first());
        while let Some(current) = node {
            let source = current.value();
            node = current.next();
            if !source.is_paused() && source.is_finished() {
                source.stop();
            }
        }
    }
    fn stop_all() {
        let music = Self::with_music(|music| music.borrow().clone());
        if let Some(music) = music {
            music.stop();
            music.release();
            Self::with_music(|music| *music.borrow_mut() = None);
        }

        let ambience = Self::with_ambience(|ambience| ambience.borrow().clone());
        if let Some(ambience) = ambience {
            ambience.stop();
            ambience.release();
            Self::with_ambience(|ambience| *ambience.borrow_mut() = None);
        }

        let mut node = Self::with_sounds(|sounds| sounds.borrow().first());
        while let Some(current) = node {
            let source = current.value();
            node = current.next();
            if source
                .sound_source_base()
                .sound_archetype
                .borrow()
                .is_some()
            {
                source.stop();
            }
        }

        if ClientSoundManager::is_available() {
            ClientSoundManager::current().update();
        }

        Sound::set_duck_target(0.0);
        Sound::set_duck_level(0.0);
        Sound::set_duck_count(0);
        Sound::set_duck_time_left(-1.0);
    }
    pub fn shutdown() {
        Self::stop_all();
        if Sound::source_count() != 0 {
            Log::warning(&format!(
                "sound reference count leaks detected: {} sounds",
                Sound::source_count()
            ));
        }
    }
    pub fn pause_all() {
        for source in Self::sources() {
            source.pause();
        }
    }
    pub fn resume_all() {
        for source in Self::sources() {
            if source.is_paused() {
                source.resume();
            }
        }
    }
    pub fn stop_all_sound(sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>) {
        let mut node = Self::with_sounds(|sounds| sounds.borrow().first());
        while let Some(current) = node {
            let source = current.value();
            node = current.next();
            let same = same_sound(
                source.sound_source_base().sound_archetype.borrow().as_ref(),
                sound,
            );
            if same {
                source.stop();
            }
        }
    }
    pub fn play_once_instance(
        sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
        options: Option<&Rc<PlayOptions>>,
        instance: &mut Option<Rc<dyn SoundSource>>,
    ) {
        if Self::count_playing(sound) != 0 {
            return;
        }

        Self::play_instance(sound, options, instance, false);
    }
    pub fn play_once(
        sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
        options: Option<&Rc<PlayOptions>>,
    ) {
        if Self::count_playing(sound) != 0 {
            return;
        }

        Self::play(sound, options, false);
    }
    pub fn play_or_restart(
        sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
        options: Option<&Rc<PlayOptions>>,
    ) {
        for source in Self::sources() {
            let same = same_sound(
                source.sound_source_base().sound_archetype.borrow().as_ref(),
                sound,
            );
            if same {
                source.set_offset(0);
                return;
            }
        }

        Self::play(sound, options, false);
    }
    pub fn play_instance(
        sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
        options: Option<&Rc<PlayOptions>>,
        instance: &mut Option<Rc<dyn SoundSource>>,
        preload: bool,
    ) -> bool {
        let Some(source) = Self::start_source(sound, options, preload) else {
            return false;
        };

        *instance = Some(source);
        true
    }
    pub fn play(
        sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
        options: Option<&Rc<PlayOptions>>,
        preload: bool,
    ) -> bool {
        let source = Self::start_source(sound, options, preload);
        if let Some(source) = &source {
            source.release();
        }
        source.is_some()
    }
    fn start_source(
        sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
        options: Option<&Rc<PlayOptions>>,
        preload: bool,
    ) -> Option<Rc<dyn SoundSource>> {
        let sound = sound?;

        let source: Rc<dyn SoundSource> =
            if !sound.is_streamed() && !options.is_some_and(|options| options.streamed.get()) {
                if options.is_some_and(|options| options.is3d.get()) {
                    SoundSource3DBase::new_rc()
                } else {
                    SoundSourceBase::new_rc(true)
                }
            } else {
                SoundStreamedSource::new()
            };

        if let Some(options) = options {
            let base = source.sound_source_base();
            base.inside.set(options.inside);
            base.looping.set(options.r#loop.get());
            base.volume.set(options.volume_decibels.get());
            source.set_position(options.position.get());
        }

        source.sound_source_base().pitch.set(sound.get_pitch());

        let offset = options.map_or(0, |options| options.offset_milliseconds.get());
        let played = if !preload {
            source.play_from(Some(sound), offset)
        } else {
            source.preload(Some(sound))
        };

        if !played {
            source.release();
            return None;
        }

        Some(source)
    }
    pub fn play_music(nickname: IdString, r#loop: bool, fade_time: f32) {
        let mut music = Self::with_music(|music| music.borrow().clone());
        Self::cross_fade(&mut music, SoundClass::Music, nickname, r#loop, fade_time);
        Self::with_music(|cell| *cell.borrow_mut() = music);
    }
    pub fn play_ambience(nickname: IdString, r#loop: bool, fade_time: f32) {
        let mut ambience = Self::with_ambience(|ambience| ambience.borrow().clone());
        Self::cross_fade(
            &mut ambience,
            SoundClass::Ambience,
            nickname,
            r#loop,
            fade_time,
        );
        Self::with_ambience(|cell| *cell.borrow_mut() = ambience);
    }
    pub fn get_music(instance: &mut Option<Rc<dyn SoundSource>>) -> bool {
        let Some(music) = Self::with_music(|music| music.borrow().clone()) else {
            return false;
        };

        *instance = Some(music.clone());
        music.add_ref();
        true
    }
    pub fn get_ambience(instance: &mut Option<Rc<dyn SoundSource>>) {
        let Some(ambience) = Self::with_ambience(|ambience| ambience.borrow().clone()) else {
            return;
        };

        *instance = Some(ambience.clone());
        ambience.add_ref();
    }
    pub fn get_ducking_defaults() -> (f32, f32, f32) {
        let cut_scene = Sound::static_view_mode() == SoundViewMode::CutScene;
        let level = if cut_scene {
            Sound::ducking_rtc_down_by()
        } else {
            Sound::ducking_spaceflight_down_by()
        };
        let fade_time = if cut_scene {
            Sound::ducking_rtc_down_time()
        } else {
            Sound::ducking_spaceflight_down_time()
        };
        let music_fade_time = Sound::music_fade_time();
        (level, fade_time, music_fade_time)
    }
    pub fn fade_music(level: f32, time: f32) {
        let music = Self::with_music(|music| music.borrow().clone());
        Self::fade_stream(music.as_ref(), level, time);
    }
    pub fn fade_ambience(level: f32, time: f32) {
        let ambience = Self::with_ambience(|ambience| ambience.borrow().clone());
        Self::fade_stream(ambience.as_ref(), level, time);
    }
    pub fn duck_begin() {
        if Sound::duck_count() == 0 {
            Sound::set_duck_time_left(Sound::ducking_spaceflight_down_time());
            Sound::set_duck_target(Sound::ducking_spaceflight_down_by());
        }

        Sound::set_duck_count(Sound::duck_count().wrapping_add(1));
    }
    pub fn duck_end() {
        Sound::set_duck_count(Sound::duck_count().wrapping_sub(1));
        if Sound::duck_count() == 0 {
            Sound::set_duck_target(0.0);
            Sound::set_duck_time_left(Sound::ducking_spaceflight_up_time());
        }
    }
    pub fn set_music_volume(volume: f32) {
        Sound::set_static_music_volume(Sound::volume_to_level(volume));
    }
    pub fn set_ambience_volume(volume: f32) {
        Sound::set_static_ambience_volume(Sound::volume_to_level(volume));
    }
    pub fn set_effects_volume(volume: f32) {
        Sound::set_static_effects_volume(Sound::volume_to_level(volume));
    }
    pub fn set_interface_volume(volume: f32) {
        Sound::set_static_interface_volume(Sound::volume_to_level(volume));
    }
    pub fn set_voice_volume(volume: f32) {
        Sound::set_static_voice_volume(Sound::volume_to_level(volume));
    }
    pub fn set_master_volume(volume: f32) {
        Sound::set_static_master_volume(Sound::volume_to_level(volume));
    }
    pub fn write_config_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.sound_config"));
        let _scope = CensusScope::new(census.clone(), "sound_config");
        census.real(Some("cockpit_attenuation"), Sound::cockpit_attenuation());
        census.real(Some("ducking_rtc_down_by"), Sound::ducking_rtc_down_by());
        census.real(
            Some("ducking_rtc_down_time"),
            Sound::ducking_rtc_down_time(),
        );
        census.real(
            Some("ducking_spaceflight_down_by"),
            Sound::ducking_spaceflight_down_by(),
        );
        census.real(
            Some("ducking_spaceflight_down_time"),
            Sound::ducking_spaceflight_down_time(),
        );
        census.real(
            Some("ducking_spaceflight_up_time"),
            Sound::ducking_spaceflight_up_time(),
        );
        census.real(Some("ducking_comm_down_by"), Sound::ducking_comm_down_by());
        census.real(
            Some("ducking_comm_down_time"),
            Sound::ducking_comm_down_time(),
        );
        census.real(Some("ducking_comm_up_time"), Sound::ducking_comm_up_time());
        census.real(Some("music_fade_time"), Sound::music_fade_time());
        census.real(Some("cross_fade_silence"), Sound::cross_fade_silence());
        census.real(
            Some("spaceflight_dialogue_pan_range"),
            Sound::spaceflight_dialogue_pan_range(),
        );
        census.real(
            Some("spaceflight_dialogue_pan_factor"),
            Sound::spaceflight_dialogue_pan_factor(),
        );
    }
    pub fn volume_to_level(volume: f32) -> f32 {
        let mut level = Sound::SILENCE;
        if volume > 0.0012886f32 {
            level = volume.ln() * 14.42695f32;
        }

        level
    }
    pub fn clamp_volume(volume: f32) -> f32 {
        if volume < Sound::SILENCE {
            Sound::SILENCE
        } else if f64::from(volume) > 0.0 {
            0.0
        } else {
            volume
        }
    }
    pub fn class_attenuation(source: &Rc<dyn SoundSource>) -> f32 {
        class_attenuation_of(source.sound_source_base())
    }
    pub fn remove_source(source: &Rc<dyn SoundSource>) {
        if !source.is_on() {
            return;
        }

        let base = source.sound_source_base();
        if base.managed {
            source.required_sound_archetype().release();
            ClientSoundManager::current().remove_active_sound(source);
        }

        let node = base.node.borrow_mut().take();
        if let Some(node) = &node {
            Self::with_sounds(|sounds| sounds.borrow().remove_node(node));
        }
        source.release();
    }
    pub fn add_source(source: &Rc<dyn SoundSource>) {
        source.add_ref();
        let node = Self::with_sounds(|sounds| sounds.borrow().add_last(source.clone()));
        *source.sound_source_base().node.borrow_mut() = Some(node);
    }
    pub fn cross_fade(
        stream: &mut Option<Rc<SoundStreamedSource>>,
        r#type: SoundClass,
        nickname: IdString,
        r#loop: bool,
        fade_time: f32,
    ) {
        let silence = Sound::cross_fade_silence();
        let mut time = Sound::music_fade_time();
        if f64::from(fade_time) >= 0.0 {
            time = fade_time;
        }

        if let Some(current) = stream.clone() {
            if !nickname.is_empty() {
                let sound_archetype = current.base.sound_archetype.borrow().clone();
                if same_sound(
                    sound_archetype.as_ref(),
                    ArchetypeClientIniSound::find(nickname).as_ref(),
                ) {
                    return;
                }
            }

            current.fade(silence, time);
            current.stop_when_faded.set(true);
            current.release();
            *stream = None;
        }

        if nickname.is_empty() {
            return;
        }

        let options = PlayOptions::new();
        options.r#loop.set(r#loop);
        options.streamed.set(true);
        options.volume_decibels.set(silence);
        let mut source: Option<Rc<dyn SoundSource>> = None;
        if !Sound::play_instance(
            ArchetypeClientIniSound::find(nickname).as_ref(),
            Some(&options),
            &mut source,
            false,
        ) {
            return;
        }

        let source = (source.expect("The sound source has no sound.") as Rc<dyn Any>)
            .downcast::<SoundStreamedSource>()
            .unwrap_or_else(|_| {
                panic!("Unable to cast object of type 'Source' to type 'StreamedSource'.")
            });
        *stream = Some(source.clone());
        source.base.r#type.set(r#type);
        source.fade(0.0, time);
    }
    pub fn fade_stream(source: Option<&Rc<SoundStreamedSource>>, level: f32, time: f32) {
        let Some(source) = source else {
            return;
        };

        let mut level = level;
        let mut time = time;
        if level > Sound::DEFAULT_FADE {
            level = if Sound::static_view_mode() == SoundViewMode::CutScene {
                Sound::ducking_rtc_down_by()
            } else {
                Sound::ducking_spaceflight_down_by()
            };
        }

        if time > Sound::DEFAULT_FADE {
            time = if Sound::static_view_mode() == SoundViewMode::CutScene {
                Sound::ducking_rtc_down_time()
            } else {
                Sound::ducking_spaceflight_down_time()
            };
        }

        source.fade(level, time);
    }
    pub fn has_ended(source: &Rc<dyn SoundSource>) -> bool {
        let base = source.sound_source_base();
        let sound_archetype = base.sound_archetype.borrow().clone();
        let Some(sound_archetype) =
            sound_archetype.filter(|_| ClientSoundManager::is_available() || !base.managed)
        else {
            return true;
        };

        if !base.started.get() || !base.managed {
            return false;
        }

        if sound_archetype.get_loaded().is_none() {
            return true;
        }

        let now = ClientSoundManager::current().get_current_time_milliseconds();
        let length = source.get_length() as u32;
        base.start_time.get().wrapping_add(length) < now
    }
}

fn same_sound(
    first: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
    second: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
) -> bool {
    match (first, second) {
        (None, None) => true,
        (Some(first), Some(second)) => Rc::ptr_eq(first, second),
        _ => false,
    }
}

fn view_attenuation_of(source: &SoundSourceBase, view: SoundViewMode) -> f32 {
    if view == SoundViewMode::Cockpit {
        if !source.inside.get() {
            return Sound::cockpit_attenuation();
        }
    } else if view == SoundViewMode::Outside && source.inside.get() {
        return Sound::INAUDIBLE;
    }

    0.0
}

fn class_attenuation_of(source: &SoundSourceBase) -> f32 {
    let mut view = 0.0f32;
    let mut level = 0.0f32;
    match source.r#type.get() {
        SoundClass::Effect => {
            view = view_attenuation_of(source, Sound::static_view_mode());
            level = Sound::duck_level() + Sound::static_effects_volume();
        }
        SoundClass::DuckedVoice => level = Sound::static_voice_volume() + Sound::duck_level(),
        SoundClass::Interface => {
            if Sound::static_view_mode() == SoundViewMode::Outside {
                view = Sound::INAUDIBLE;
            } else {
                level = Sound::static_interface_volume();
            }
        }
        SoundClass::Voice => level = Sound::static_voice_volume(),
        SoundClass::Music => level = Sound::static_music_volume() + Sound::duck_level(),
        SoundClass::Ambience => {
            view = view_attenuation_of(source, Sound::static_view_mode());
            level = Sound::static_ambience_volume() + Sound::duck_level();
        }
    }

    level + Sound::static_master_volume() + view
}

#[derive(Default)]
pub struct SoundSourceBase {
    pub this: Weak<Self>,
    pub base: OnceCell<AudioSourceRef>,
    pub r#type: Cell<SoundClass>,
    pub pause_time: Cell<u32>,
    pub looping: Cell<bool>,
    pub inside: Cell<bool>,
    pub managed: bool,
    pub started: Cell<bool>,
    pub timed: Cell<bool>,
    pub pitch: Cell<f32>,
    pub start_time: Cell<u32>,
    pub sound_archetype: RefCell<Option<Rc<dyn ArchetypeClientSoundArchetype>>>,
    pub volume: Cell<f32>,
    pub pan: Cell<f32>,
    pub reference_count: Cell<u32>,
    pub priority: Cell<f32>,
    pub node: RefCell<Option<Rc<SoundSourceNode>>>,
}

impl SoundSourceBase {
    pub fn new(managed: bool) -> Self {
        let value = Self {
            this: Weak::new(),
            base: OnceCell::new(),
            r#type: Cell::new(SoundClass::default()),
            pause_time: Cell::new(0),
            looping: Cell::new(false),
            inside: Cell::new(false),
            managed,
            started: Cell::new(false),
            timed: Cell::new(false),
            pitch: Cell::new(0.0),
            start_time: Cell::new(0),
            sound_archetype: RefCell::new(None),
            volume: Cell::new(0.0),
            pan: Cell::new(0.0),
            reference_count: Cell::new(1),
            priority: Cell::new(Sound::MAX_PRIORITY),
            node: RefCell::new(None),
        };
        Sound::set_source_count(Sound::source_count().wrapping_add(1));
        value
    }
    pub fn new_rc(managed: bool) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(managed);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait SoundSource: Any {
    fn sound_source_base(&self) -> &SoundSourceBase;
    fn sound_source_rc(&self) -> Rc<dyn SoundSource>;
    fn is3_d(&self) -> bool {
        sound_source_is3_d(self)
    }
    fn world_position(&self) -> Vector {
        sound_source_world_position(self)
    }
    fn attenuation(&self) -> f32 {
        let base = self.sound_source_base();
        let sound_archetype = base.sound_archetype.borrow().clone();
        match sound_archetype {
            None => 0.0,
            Some(sound_archetype) => (class_attenuation_of(base)
                + (sound_archetype.get_attenuation() as f32 + base.volume.get()))
            .clamp(Sound::SILENCE, 0.0),
        }
    }
    fn pitch_shift(&self) -> f32 {
        let base = self.sound_source_base();
        let sound_archetype = base.sound_archetype.borrow().clone();
        if sound_archetype.is_some_and(|sound_archetype| sound_archetype.is_pitch_bendable()) {
            base.pitch.get()
        } else {
            0.0
        }
    }
    fn min_distance(&self) -> f32 {
        let sound_archetype = self.sound_source_base().sound_archetype.borrow().clone();
        match sound_archetype {
            Some(sound_archetype) => sound_archetype.get_min_distance(),
            None => 1.0,
        }
    }
    fn max_distance(&self) -> f32 {
        let sound_archetype = self.sound_source_base().sound_archetype.borrow().clone();
        match sound_archetype {
            Some(sound_archetype) => {
                sound_archetype.get_max_distance()
                    * PerformanceOptions::get_enum_option(
                        PerformanceOptionsEnumOptionType::SoundMaxDistanceScale,
                    )
            }
            None => f32::INFINITY,
        }
    }
    fn audio_source(&self) -> AudioSourceRef {
        self.sound_source_base()
            .base
            .get_or_init(|| AudioSourceAdapter::new_ref(Rc::downgrade(&self.sound_source_rc())))
            .clone()
    }
    fn describe(&self, state: &mut SoundSourceState) {
        sound_source_describe(self, state)
    }
    fn preload(&self, sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>) -> bool {
        sound_source_preload(self, sound)
    }
    fn is_paused(&self) -> bool {
        sound_source_is_paused(self)
    }
    fn set_loop(&self, r#loop: bool) {
        sound_source_set_loop(self, r#loop)
    }
    fn set_position(&self, position: Vector) {
        sound_source_set_position(self, position)
    }
    fn set_velocity(&self, velocity: Vector) {
        sound_source_set_velocity(self, velocity)
    }
    fn attach(&self, instance: Option<&Rc<EngineInstance>>, offset: Transform) {
        sound_source_attach(self, instance, offset)
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        sound_source_get_instance(self)
    }
    fn is_faded_out(&self) -> bool {
        sound_source_is_faded_out(self)
    }
    fn required_sound_archetype(&self) -> Rc<dyn ArchetypeClientSoundArchetype> {
        self.sound_source_base()
            .sound_archetype
            .borrow()
            .clone()
            .expect("The sound source has no sound.")
    }
    fn delete(&self) {
        sound_source_delete(self)
    }
    fn add_ref(&self) {
        sound_source_add_ref(self)
    }
    fn release(&self) {
        sound_source_elease(self)
    }
    fn instance_started(&self) {
        self.add_ref();
        self.start();
    }
    fn instance_released(&self) {
        self.release();
    }
    fn start(&self) {
        sound_source_start(self)
    }
    fn get_start_time(&self) -> u32 {
        sound_source_get_start_time(self)
    }
    fn is_on(&self) -> bool {
        sound_source_is_on(self)
    }
    fn is_looping(&self) -> bool {
        sound_source_is_looping(self)
    }
    fn play_from(
        &self,
        sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
        offset: i32,
    ) -> bool {
        sound_source_play_from(self, sound, offset)
    }
    fn stop(&self) {
        sound_source_stop(self)
    }
    fn set_offset(&self, offset: i32) {
        sound_source_set_offset(self, offset)
    }
    fn pause(&self) {
        sound_source_pause(self)
    }
    fn resume(&self) {
        sound_source_esume(self)
    }
    fn is_finished(&self) -> bool {
        sound_source_is_finished(self)
    }
    fn get_length(&self) -> i32 {
        sound_source_get_length(self)
    }
    fn update_priority(&self, ear: Vector) {
        sound_source_update_priority(self, ear)
    }
    fn set_volume(&self, volume: f32) {
        sound_source_set_volume(self, volume)
    }
    fn set_pan(&self, pan: f32) {
        sound_source_set_pan(self, pan)
    }
    fn set_pitch(&self, pitch: f32) {
        sound_source_set_pitch(self, pitch)
    }
    fn update_frame(&self, ear: Vector, seconds: f32) -> bool {
        sound_source_update_frame(self, ear, seconds)
    }
    fn get_view_attenuation(&self, view: SoundViewMode) -> f32 {
        view_attenuation_of(self.sound_source_base(), view)
    }
}

pub fn sound_source_describe<This: SoundSource + ?Sized>(
    this: &This,
    state: &mut SoundSourceState,
) {
    let base = this.sound_source_base();
    state.archetype = this.required_sound_archetype().get_loaded();
    state.is_on = this.is_on();
    if state.is_on {
        state.start_time = this.get_start_time();
    }
    state.is_3d = this.is3_d();
    state.is_looping = this.is_looping();
    state.attenuation = this.attenuation();
    state.position = ClientSoundManager::to_audio(this.world_position());
    state.max_distance = this.max_distance();
    state.min_distance = this.min_distance();
    state.cone = SoundCone::OPEN;
    state.pan = base.pan.get();
    state.pitch = this.pitch_shift();
}

pub fn sound_source_is3_d<This: SoundSource + ?Sized>(_this: &This) -> bool {
    false
}

pub fn sound_source_world_position<This: SoundSource + ?Sized>(_this: &This) -> Vector {
    Vector::default()
}

pub fn sound_source_preload<This: SoundSource + ?Sized>(
    _this: &This,
    _sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
) -> bool {
    false
}

pub fn sound_source_is_paused<This: SoundSource + ?Sized>(this: &This) -> bool {
    this.sound_source_base().pause_time.get() != 0
}

pub fn sound_source_set_loop<This: SoundSource + ?Sized>(this: &This, r#loop: bool) {
    this.sound_source_base().looping.set(r#loop);
}

pub fn sound_source_set_position<This: SoundSource + ?Sized>(_this: &This, _position: Vector) {}

pub fn sound_source_set_velocity<This: SoundSource + ?Sized>(_this: &This, _velocity: Vector) {}

pub fn sound_source_attach<This: SoundSource + ?Sized>(
    _this: &This,
    _instance: Option<&Rc<EngineInstance>>,
    _offset: Transform,
) {
}

pub fn sound_source_get_instance<This: SoundSource + ?Sized>(
    _this: &This,
) -> Option<Rc<EngineInstance>> {
    None
}

pub fn sound_source_is_faded_out<This: SoundSource + ?Sized>(_this: &This) -> bool {
    false
}

pub fn sound_source_delete<This: SoundSource + ?Sized>(this: &This) {
    Sound::remove_source(&this.sound_source_rc());
    Sound::set_source_count(Sound::source_count().wrapping_sub(1));
}

pub fn sound_source_add_ref<This: SoundSource + ?Sized>(this: &This) {
    let base = this.sound_source_base();
    base.reference_count
        .set(base.reference_count.get().wrapping_add(1));
}

pub fn sound_source_elease<This: SoundSource + ?Sized>(this: &This) {
    let base = this.sound_source_base();
    base.reference_count
        .set(base.reference_count.get().wrapping_sub(1));
    let count = base.reference_count.get();
    if count == 0 {
        this.delete();
    }
}

pub fn sound_source_start<This: SoundSource + ?Sized>(this: &This) {
    let base = this.sound_source_base();
    if base.started.get() {
        return;
    }

    if base.managed && !base.timed.get() {
        let mut time = ClientSoundManager::current().get_current_time_milliseconds();
        if base.start_time.get() != 0 {
            time = time.wrapping_sub(base.start_time.get());
        }

        base.start_time.set(time);
        base.timed.set(true);
    }

    base.started.set(true);
}

pub fn sound_source_get_start_time<This: SoundSource + ?Sized>(this: &This) -> u32 {
    if !this.sound_source_base().timed.get() {
        this.start();
    }

    this.sound_source_base().start_time.get()
}

pub fn sound_source_is_on<This: SoundSource + ?Sized>(this: &This) -> bool {
    this.sound_source_base().node.borrow().is_some()
}

pub fn sound_source_is_looping<This: SoundSource + ?Sized>(this: &This) -> bool {
    this.sound_source_base().looping.get()
}

pub fn sound_source_play_from<This: SoundSource + ?Sized>(
    this: &This,
    sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
    offset: i32,
) -> bool {
    let Some(sound) = sound else {
        return false;
    };

    let base = this.sound_source_base();
    if this.is_on() {
        if sound
            .archetype_client_sound_archetype_base()
            .nickname
            .get()
            .id
            == this
                .required_sound_archetype()
                .archetype_client_sound_archetype_base()
                .nickname
                .get()
                .id
        {
            this.set_offset(offset);
            return true;
        }

        this.stop();
        Log::warning(&format!(
            "attempted to re-play active sound ({})",
            sound.get_file()
        ));
    }

    let lod_sound = sound.get_lod_sound();
    *base.sound_archetype.borrow_mut() = lod_sound.clone();
    let Some(sound_archetype) = lod_sound else {
        return false;
    };

    base.r#type.set(sound_archetype.get_sound_type());
    base.start_time.set(offset as u32);
    base.started.set(false);
    base.timed.set(false);
    if !base.managed {
        Sound::add_source(&this.sound_source_rc());
        return true;
    }

    if !ClientSoundManager::is_available() || !sound_archetype.add_ref() {
        return false;
    }

    Sound::add_source(&this.sound_source_rc());
    true
}

pub fn sound_source_stop<This: SoundSource + ?Sized>(this: &This) {
    Sound::remove_source(&this.sound_source_rc());
}

pub fn sound_source_set_offset<This: SoundSource + ?Sized>(this: &This, offset: i32) {
    let base = this.sound_source_base();
    if base.timed.get() {
        base.start_time.set(
            ClientSoundManager::current()
                .get_current_time_milliseconds()
                .wrapping_sub(offset as u32),
        );
    } else {
        base.start_time.set(offset as u32);
    }
}

pub fn sound_source_pause<This: SoundSource + ?Sized>(this: &This) {
    if ClientSoundManager::is_available() {
        this.sound_source_base()
            .pause_time
            .set(ClientSoundManager::current().get_current_time_milliseconds());
        ClientSoundManager::current().pause_sound(&this.sound_source_rc());
    }
}

pub fn sound_source_esume<This: SoundSource + ?Sized>(this: &This) {
    if ClientSoundManager::is_available() {
        let base = this.sound_source_base();
        if base.timed.get() {
            base.start_time.set(
                base.start_time.get().wrapping_add(
                    ClientSoundManager::current()
                        .get_current_time_milliseconds()
                        .wrapping_sub(base.pause_time.get()),
                ),
            );
        }

        ClientSoundManager::current().resume_sound(&this.sound_source_rc());
        base.pause_time.set(0);
    }
}

pub fn sound_source_is_finished<This: SoundSource + ?Sized>(this: &This) -> bool {
    if this.sound_source_base().looping.get() {
        return false;
    }

    Sound::has_ended(&this.sound_source_rc())
}

pub fn sound_source_get_length<This: SoundSource + ?Sized>(this: &This) -> i32 {
    let sound_archetype = this.sound_source_base().sound_archetype.borrow().clone();
    let Some(archetype) = sound_archetype
        .and_then(|sound_archetype| sound_archetype.get_loaded())
        .filter(|archetype| !archetype.borrow().destroyed())
    else {
        return 0;
    };

    let pitch_shift = this.pitch_shift();
    archetype.borrow().duration(pitch_shift) as i32
}

pub fn sound_source_update_priority<This: SoundSource + ?Sized>(this: &This, ear: Vector) {
    let base = this.sound_source_base();
    if this.attenuation() <= Sound::SILENCE {
        base.priority.set(Sound::MAX_PRIORITY);
        return;
    }

    if !this.is3_d() {
        base.priority.set(if base.volume.get() <= Sound::SILENCE {
            Sound::MAX_PRIORITY
        } else {
            Sound::FLAT_PRIORITY
        });
        return;
    }

    let distance_squared = (ear - this.world_position()).magnitude_squared();
    let max_distance = this.max_distance();
    if max_distance * max_distance < distance_squared {
        base.priority.set(Sound::MAX_PRIORITY);
        return;
    }

    base.priority.set(
        (10.0
            * f64::from(this.min_distance() * FastMath::inverse_square_root(distance_squared))
                .log10()) as f32,
    );
}

pub fn sound_source_set_volume<This: SoundSource + ?Sized>(this: &This, volume: f32) {
    let base = this.sound_source_base();
    if volume < Sound::SILENCE {
        base.volume.set(Sound::SILENCE);
    } else if f64::from(volume) > 0.0 {
        base.volume.set(0.0);
    } else {
        base.volume.set(volume);
    }
}

pub fn sound_source_set_pan<This: SoundSource + ?Sized>(this: &This, pan: f32) {
    this.sound_source_base()
        .pan
        .set(pan.clamp(-Positional::MAX_PAN_DECIBELS, Positional::MAX_PAN_DECIBELS));
}

pub fn sound_source_set_pitch<This: SoundSource + ?Sized>(this: &This, pitch: f32) {
    this.sound_source_base()
        .pitch
        .set(pitch.clamp(-SoundArchetype::MAX_PITCH, SoundArchetype::MAX_PITCH));
}

pub fn sound_source_update_frame<This: SoundSource + ?Sized>(
    this: &This,
    ear: Vector,
    _seconds: f32,
) -> bool {
    this.update_priority(ear);
    !this.is_finished()
}

impl SoundSource for SoundSourceBase {
    fn sound_source_base(&self) -> &SoundSourceBase {
        self
    }
    fn sound_source_rc(&self) -> Rc<dyn SoundSource> {
        self.rc()
    }
}

#[derive(Default)]
pub struct SoundSource3DBase {
    pub this: Weak<Self>,
    pub base: SoundSourceBase,
    pub position: Cell<Vector>,
    pub cone_orientation: Vector,
    pub velocity: Cell<Vector>,
    pub cone_inner: Cell<f32>,
    pub cone_outer: Cell<f32>,
    pub cone_outside_volume: Cell<f32>,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    instance_destroyed: RefCell<Option<DestroyedHandler>>,
}

impl SoundSource3DBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: SoundSourceBase::new(true),
            position: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            cone_orientation: Vector::new(0.0, 0.0, 1.0),
            velocity: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            cone_inner: Cell::new(0.0),
            cone_outer: Cell::new(SoundCone::FULL_ANGLE as f32),
            cone_outside_volume: Cell::new(0.0),
            instance: RefCell::new(None),
            instance_destroyed: RefCell::new(None),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait SoundSource3D: SoundSource {
    fn sound_source3_d_base(&self) -> &SoundSource3DBase;
    fn sound_source3_d_rc(&self) -> Rc<dyn SoundSource3D>;
    fn describe(&self, state: &mut SoundSourceState) {
        sound_source3_d_describe(self, state)
    }
    fn has_cone(&self) -> bool {
        let base = self.sound_source3_d_base();
        base.cone_inner.get() > 0.0 || base.cone_outer.get() < SoundCone::FULL_ANGLE as f32
    }
    fn instance(&self) -> Option<Rc<EngineInstance>> {
        self.sound_source3_d_base().instance.borrow().clone()
    }
    fn set_instance(&self, value: Option<Rc<EngineInstance>>) {
        *self.sound_source3_d_base().instance.borrow_mut() = value;
    }
    fn instance_destroyed_handler(&self) -> DestroyedHandler {
        let base = self.sound_source3_d_base();
        if let Some(handler) = base.instance_destroyed.borrow().as_ref() {
            return handler.clone();
        }
        let source = Rc::downgrade(&self.sound_source3_d_rc());
        let handler: DestroyedHandler = Rc::new(move |instance: &Rc<EngineInstance>| {
            if let Some(source) = source.upgrade() {
                source.instance_destroyed(instance);
            }
        });
        *base.instance_destroyed.borrow_mut() = Some(handler.clone());
        handler
    }
    fn instance_destroyed(&self, instance: &Rc<EngineInstance>) {
        let base = self.sound_source3_d_base();
        base.position
            .set(instance.transform().rotate_translate(base.position.get()));
        self.set_instance(None);
    }
    fn set_cone_angles(&self, inner: f32, outer: f32) {
        let base = self.sound_source3_d_base();
        base.cone_inner.set(inner);
        base.cone_outer.set(outer);
    }
}

pub fn sound_source3_d_describe<This: SoundSource3D + ?Sized>(
    this: &This,
    state: &mut SoundSourceState,
) {
    sound_source_describe(this, state);
    let base = this.sound_source3_d_base();
    let instance = this.instance();
    let velocity = match &instance {
        Some(instance) => instance
            .owner()
            .map_or(Vector::new(0.0, 0.0, 0.0), |owner| owner.get_velocity()),
        None => base.velocity.get(),
    };
    state.velocity = ClientSoundManager::to_audio(velocity);
    if this.has_cone() {
        let orientation = match &instance {
            Some(instance) => instance.orientation() * base.cone_orientation,
            None => base.cone_orientation,
        };
        state.cone = SoundCone::new(
            FloatConversion::float_to_long(base.cone_inner.get()) as u32,
            FloatConversion::float_to_long(base.cone_outer.get()) as u32,
            ClientSoundManager::to_audio(orientation),
            base.cone_outside_volume.get(),
        );
    }
}

pub fn sound_source3_d_delete<This: SoundSource3D + ?Sized>(this: &This) {
    if let Some(instance) = this.instance() {
        instance.remove_destroyed(&this.instance_destroyed_handler());
    }
    sound_source_delete(this);
}

pub fn sound_source3_d_is3_d<This: SoundSource3D + ?Sized>(_this: &This) -> bool {
    true
}

pub fn sound_source3_d_world_position<This: SoundSource3D + ?Sized>(this: &This) -> Vector {
    let position = this.sound_source3_d_base().position.get();
    match this.instance() {
        Some(instance) => instance.transform().rotate_translate(position),
        None => position,
    }
}

pub fn sound_source3_d_get_instance<This: SoundSource3D + ?Sized>(
    this: &This,
) -> Option<Rc<EngineInstance>> {
    this.instance()
}

pub fn sound_source3_d_set_position<This: SoundSource3D + ?Sized>(this: &This, position: Vector) {
    let base = this.sound_source3_d_base();
    match this.instance() {
        Some(instance) => base
            .position
            .set(instance.transform().inverse_rotate_translate(position)),
        None => base.position.set(position),
    }
}

pub fn sound_source3_d_set_velocity<This: SoundSource3D + ?Sized>(this: &This, velocity: Vector) {
    this.sound_source3_d_base().velocity.set(velocity);
}

pub fn sound_source3_d_attach<This: SoundSource3D + ?Sized>(
    this: &This,
    instance: Option<&Rc<EngineInstance>>,
    offset: Transform,
) {
    if let Some(current) = this.instance() {
        current.remove_destroyed(&this.instance_destroyed_handler());
    }
    this.set_instance(EngineInstance::live(instance));
    if let Some(current) = this.instance() {
        current.add_destroyed(this.instance_destroyed_handler());
    }
    this.sound_source3_d_base().position.set(offset.translation);
}

pub fn sound_source3_d_update_frame<This: SoundSource3D + ?Sized>(
    this: &This,
    ear: Vector,
    seconds: f32,
) -> bool {
    let base = this.sound_source3_d_base();
    if this.instance().is_none() {
        base.position
            .set(base.position.get() + base.velocity.get() * seconds);
    }

    this.update_priority(ear);
    !this.is_finished()
}

impl SoundSource for SoundSource3DBase {
    fn sound_source_base(&self) -> &SoundSourceBase {
        &self.base
    }
    fn sound_source_rc(&self) -> Rc<dyn SoundSource> {
        self.rc()
    }
    fn is3_d(&self) -> bool {
        sound_source3_d_is3_d(self)
    }
    fn world_position(&self) -> Vector {
        sound_source3_d_world_position(self)
    }
    fn describe(&self, state: &mut SoundSourceState) {
        sound_source3_d_describe(self, state)
    }
    fn set_position(&self, position: Vector) {
        sound_source3_d_set_position(self, position)
    }
    fn set_velocity(&self, velocity: Vector) {
        sound_source3_d_set_velocity(self, velocity)
    }
    fn attach(&self, instance: Option<&Rc<EngineInstance>>, offset: Transform) {
        sound_source3_d_attach(self, instance, offset)
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        sound_source3_d_get_instance(self)
    }
    fn delete(&self) {
        sound_source3_d_delete(self)
    }
    fn update_frame(&self, ear: Vector, seconds: f32) -> bool {
        sound_source3_d_update_frame(self, ear, seconds)
    }
}

impl SoundSource3D for SoundSource3DBase {
    fn sound_source3_d_base(&self) -> &SoundSource3DBase {
        self
    }
    fn sound_source3_d_rc(&self) -> Rc<dyn SoundSource3D> {
        self.rc()
    }
}

#[derive(Default)]
pub struct SoundStreamedSource {
    pub this: Weak<Self>,
    pub base: SoundSourceBase,
    pub stream: RefCell<Option<AudioStreamRef>>,
    pub fade_target: Cell<f32>,
    pub fade_time_left: Cell<f32>,
    pub stop_when_faded: Cell<bool>,
}

impl SoundStreamedSource {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SoundSourceBase::new(false),
            stream: RefCell::new(None),
            fade_target: Cell::new(0.0),
            fade_time_left: Cell::new(-1.0),
            stop_when_faded: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn is_music(&self) -> bool {
        Sound::with_music(|music| {
            music
                .borrow()
                .as_ref()
                .is_some_and(|music| std::ptr::eq(Rc::as_ptr(music), self))
        })
    }
    pub fn fade(&self, level: f32, time: f32) {
        self.fade_target.set(level);
        self.fade_time_left.set(time);
    }
    pub fn start_stream(&self, sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>, offset: i32) {
        if ClientStreamer::started()
            && self.stream.borrow().is_some()
            && sound_source_play_from(self, sound, offset)
        {
            self.update_volume();
            let stream = self.stream.borrow().clone();
            if let Some(stream) = stream {
                stream.restart();
                if stream.status() == StreamStatus::Invalid {
                    Log::warning(&format!(
                        "Bad streamer status upon starting sound {}",
                        sound.map(|sound| sound.get_file()).unwrap_or_default()
                    ));
                }
            }
        }
    }
    pub fn update_volume(&self) {
        let stream = self.stream.borrow().clone();
        let sound_archetype = self.base.sound_archetype.borrow().clone();
        let (Some(stream), Some(sound_archetype)) = (stream, sound_archetype) else {
            return;
        };

        stream.set_volume(
            class_attenuation_of(&self.base)
                + sound_archetype.get_attenuation() as f32
                + self.base.volume.get(),
        );
    }
}

impl SoundSource for SoundStreamedSource {
    fn sound_source_base(&self) -> &SoundSourceBase {
        &self.base
    }
    fn sound_source_rc(&self) -> Rc<dyn SoundSource> {
        self.rc()
    }
    fn preload(&self, sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>) -> bool {
        if ClientStreamer::started() {
            let sound = Required::require(sound);
            let stream = ClientStreamer::open(&sound.get_file(), false, self.is_looping());
            *self.stream.borrow_mut() = stream;
            if self.stream.borrow().is_none() {
                Log::warning(&format!(
                    "Failed to start streamer sound {}",
                    sound.get_file()
                ));
                return false;
            }
        }

        true
    }
    fn set_loop(&self, r#loop: bool) {
        if r#loop == self.is_looping() {
            return;
        }

        if self.is_on() && r#loop {
            Log::error(&format!(
                "streamed source {} attributes changing _after_ the stream was started",
                self.required_sound_archetype().get_file()
            ));
        }

        self.base.looping.set(r#loop);
    }
    fn is_faded_out(&self) -> bool {
        self.stop_when_faded.get() && self.base.volume.get() <= self.fade_target.get()
    }
    fn play_from(
        &self,
        sound: Option<&Rc<dyn ArchetypeClientSoundArchetype>>,
        offset: i32,
    ) -> bool {
        self.preload(sound);
        self.start_stream(sound, offset);
        self.stream.borrow().is_some()
    }
    fn stop(&self) {
        let stream = self.stream.borrow_mut().take();
        if let Some(stream) = stream {
            stream.dispose();
        }

        self.fade_target.set(0.0);
        self.fade_time_left.set(-1.0);
        sound_source_stop(self);
    }
    fn set_offset(&self, _offset: i32) {
        Log::error("Tried to restart streaming sound");
    }
    fn pause(&self) {
        let stream = self.stream.borrow().clone();
        if !self.is_music()
            && ClientStreamer::started()
            && let Some(stream) = stream
        {
            self.base.pause_time.set(1);
            stream.stop();
        }
    }
    fn resume(&self) {
        let stream = self.stream.borrow().clone();
        if !self.is_music()
            && ClientStreamer::started()
            && let Some(stream) = stream
        {
            stream.restart();
            self.base.pause_time.set(0);
        }
    }
    fn is_finished(&self) -> bool {
        let stream = self.stream.borrow().clone();
        if let Some(stream) = stream
            && !self.is_faded_out()
        {
            let status = stream.status();
            if status != StreamStatus::Completed && status != StreamStatus::Invalid {
                return sound_source_is_finished(self);
            }
        }

        true
    }
    fn set_volume(&self, volume: f32) {
        self.base.volume.set(Sound::clamp_volume(volume));
        self.fade(self.base.volume.get(), 0.0);
        self.update_volume();
    }
    fn set_pan(&self, pan: f32) {
        sound_source_set_pan(self, pan);
        let stream = self.stream.borrow().clone();
        if let Some(stream) = stream {
            stream.set_pan(self.base.pan.get());
        }
    }
    fn update_frame(&self, ear: Vector, seconds: f32) -> bool {
        self.update_priority(ear);
        if self.is_finished() {
            return false;
        }

        let mut level = self.base.volume.get();
        let mut fade_time_left = self.fade_time_left.get();
        let stepped = Sound::fade_step(
            level,
            self.fade_target.get(),
            seconds,
            &mut fade_time_left,
            &mut level,
        );
        self.fade_time_left.set(fade_time_left);
        if stepped {
            self.base.volume.set(Sound::clamp_volume(level));
        }

        self.update_volume();
        true
    }
}
