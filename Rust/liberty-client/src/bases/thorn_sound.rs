use crate::bases::CharacterObject;
use crate::bases::ScriptSequenceController;
use crate::bases::ThornComponent;
use crate::bases::ThornComponentBase;
use crate::bases::ThornScript;
use crate::bases::thorn_component_delete;
use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::ArchetypeClientVoiceArchetype;
use crate::common::PlayOptions;
use crate::common::Sound;
use crate::common::SoundSource;
use crate::common::VoiceProfile;
use liberty_audio::SoundCone;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_files::ini::Numbers;
use liberty_game::GameRandom;
use liberty_game::common::Csys;
use liberty_game::common::IdString;
use liberty_game::common::NicknameId;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_platform::starts_with_ignore_case;
use liberty_thorn::AudioPropertyIndex;
use liberty_thorn::PropertySet;
use liberty_thorn::ThornAudioProperties;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use liberty_thorn::ThornEvent;
use liberty_thorn::ThornSoundEvent;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThornSound {
    pub this: Weak<Self>,
    pub base: ThornComponentBase,
    pub name: RefCell<Option<String>>,
    pub speaker: RefCell<Option<String>>,
    pub is_voice_line: Cell<bool>,
    pub spatial: Cell<bool>,
    pub is_background_ambience: Cell<bool>,
    pub is_background_music: Cell<bool>,
    pub is_rebuff_line: Cell<bool>,
    pub archetype: RefCell<Option<Rc<dyn ArchetypeClientSoundArchetype>>>,
    pub source: RefCell<Option<Rc<dyn SoundSource>>>,
    pub sequence_volume: Cell<bool>,
    pub attenuation: Cell<f32>,
    pub pan: Cell<f32>,
    pub min_distance: Cell<f32>,
    pub max_distance: Cell<f32>,
    pub inner_angle: Cell<u32>,
    pub outer_angle: Cell<u32>,
    pub outer_attenuation: Cell<f32>,
    pub reverb_mix: Cell<f32>,
    pub frame: Rc<Csys>,
}

impl ThornSound {
    pub const TRENT_LINE_PREFIX: &str = "$BGCS_Trent_";
    pub fn new(
        csys: &Rc<Csys>,
        script: &Rc<ThornScript>,
        entity: &Rc<dyn ThornEntity>,
    ) -> Rc<Self> {
        let frame = Csys::new();
        frame.set_identity();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ThornComponentBase::new(csys, script.clone(), entity),
            name: RefCell::new(None),
            speaker: RefCell::new(None),
            is_voice_line: Cell::new(false),
            spatial: Cell::new(false),
            is_background_ambience: Cell::new(false),
            is_background_music: Cell::new(false),
            is_rebuff_line: Cell::new(false),
            archetype: RefCell::new(None),
            source: RefCell::new(None),
            sequence_volume: Cell::new(false),
            attenuation: Cell::new(0.0),
            pan: Cell::new(0.0),
            min_distance: Cell::new(1.0e9),
            max_distance: Cell::new(1.0e9),
            inner_angle: Cell::new(SoundCone::FULL_ANGLE),
            outer_angle: Cell::new(SoundCone::FULL_ANGLE),
            outer_attenuation: Cell::new(0.0),
            reverb_mix: Cell::new(0.0),
            frame,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn apply_attenuation(&self, attenuation: f32) {
        self.attenuation.set(attenuation);
        if self.is_background_ambience.get() {
            ScriptSequenceController::instance().set_volume(attenuation);
        }
    }
    pub fn release(&self) {
        let source = self.source.borrow().clone();
        self.base.script.remove_sound(source.as_ref());
        if let Some(source) = source {
            source.stop();
            source.release();
            *self.source.borrow_mut() = None;
        }
    }
    pub fn init(&self, name: Option<String>, voice: bool) {
        *self.name.borrow_mut() = name.clone();
        self.is_voice_line.set(voice);
        if name
            .as_deref()
            .is_some_and(|name| eq_ignore_case(name, ThornScript::BACKGROUND_AMBIENT))
        {
            self.is_background_ambience.set(true);
            let mut source = self.source.borrow().clone();
            Sound::get_ambience(&mut source);
            *self.source.borrow_mut() = source;
            return;
        }
        if name
            .as_deref()
            .is_some_and(|name| eq_ignore_case(name, ThornScript::BACKGROUND_MUSIC))
        {
            self.is_background_music.set(true);
            let mut source = self.source.borrow().clone();
            Sound::get_music(&mut source);
            *self.source.borrow_mut() = source;
            return;
        }
        if !voice && name.as_deref().is_some_and(|name| !name.is_empty()) {
            *self.archetype.borrow_mut() =
                ArchetypeClientIniSound::find(IdString::new_name(name.as_deref()));
        }
    }
    pub fn load_voice(&self, voice_id: u32, character: &Rc<CharacterObject>) {
        let name = self.name.borrow().clone().unwrap_or_default();
        if !self.is_voice_line.get() || name.is_empty() {
            return;
        }

        let mut line = name.clone();
        if eq_ignore_case(&name, CharacterObject::BASE_NAME_LINE)
            || eq_ignore_case(&name, CharacterObject::BASE_RUN_BY_LINE)
            || eq_ignore_case(&name, CharacterObject::MY_FACTION_MALE_LINE)
            || eq_ignore_case(&name, CharacterObject::MY_FACTION_FEMALE_LINE)
        {
            line = character.get_line(Some(&name));
            self.is_rebuff_line.set(false);
        }
        if eq_ignore_case(&name, CharacterObject::FACTION_REBUFF_MALE_LINE)
            || eq_ignore_case(&name, CharacterObject::FACTION_REBUFF_FEMALE_LINE)
        {
            line = character.get_line(Some(&name));
            self.is_rebuff_line.set(true);
        }

        if starts_with_ignore_case(&name, Self::TRENT_LINE_PREFIX) {
            let underscore = name.rfind('_').unwrap_or(0);
            let count = Numbers::parse_clamped_int(&name[underscore + 1..]);
            line = format!("{}{}", &name[2..underscore], GameRandom::next(count));
            self.is_rebuff_line.set(false);
        }

        let id = NicknameId::create(Some(&line));
        let Some(profile) = VoiceProfile::find(voice_id) else {
            Log::error(&format!("Voice profile {voice_id} does not exist"));
            return;
        };

        let Some(found) = profile.find_line(id) else {
            Log::error(&format!(
                "Voice profile {} ({voice_id:x}) does not support message {line}",
                profile.get_name()
            ));
            return;
        };
        *self.archetype.borrow_mut() = Some(found);
    }
    pub fn set_speaker(&self, speaker: Option<String>) {
        if speaker.is_some() {
            *self.speaker.borrow_mut() = speaker;
        }
    }
    pub fn is_finished(&self) -> bool {
        let source = self.source.borrow().clone();
        source.is_some_and(|source| self.is_rebuff_line.get() && source.is_finished())
    }
}

impl ThornComponent for ThornSound {
    fn thorn_component_base(&self) -> &ThornComponentBase {
        &self.base
    }
    fn thorn_component_rc(&self) -> Rc<dyn ThornComponent> {
        self.rc()
    }
    fn set_attenuation(&self, attenuation: f32) {
        self.apply_attenuation(attenuation);
        self.update_sound();
    }
    fn link(&self, components: &mut [Option<Rc<dyn ThornComponent>>], count: i32) {
        if !self.is_voice_line.get() {
            return;
        }

        let speaker = self.speaker.borrow().clone();
        let mut voice_id = 0;
        let mut character: Option<Rc<CharacterObject>> = None;
        for component in components[..count as usize].iter().flatten() {
            if component.get_speaker(speaker.as_deref(), &mut voice_id, &mut character) {
                if let Some(character) = &character {
                    self.load_voice(voice_id, character);
                }
                return;
            }
        }
        Log::error(&format!(
            "Speaker name {} for sound {} in script {} does not match any entity names, sound cannot play",
            speaker.as_deref().unwrap_or(""),
            self.name.borrow().as_deref().unwrap_or(""),
            self.base.script.name.borrow().as_deref().unwrap_or("")
        ));
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        None
    }
    fn update_sound(&self) {
        let mut volume = ScriptSequenceController::instance().volume.get();
        if self.is_background() || !self.sequence_volume.get() {
            volume = 0.0;
        }
        let source = self.source.borrow().clone();
        if let Some(source) = source {
            source.set_volume(volume + self.attenuation.get());
            source.set_pan(self.pan.get());
            source.set_position(self.frame.position.get());
        }
    }
    fn is_background(&self) -> bool {
        self.is_background_music.get() || self.is_background_ambience.get()
    }
    fn delete(&self) {
        *self.name.borrow_mut() = None;
        *self.speaker.borrow_mut() = None;
        if !self.is_background() {
            self.release();
        } else {
            let source = self.source.borrow_mut().take();
            if let Some(source) = source {
                source.release();
            }
        }
        thorn_component_delete(self);
    }
}

impl ThornControl for ThornSound {
    fn set_position(&self, position: Vector) {
        self.frame.position.set(position);
        self.update_sound();
    }
    fn set_orientation(&self, orientation: Matrix3) {
        self.frame.orientation.set(orientation);
    }
    fn get_position(&self, _position: Vector) -> Vector {
        self.frame.position.get()
    }
    fn get_orientation(&self, _orientation: Matrix3) -> Matrix3 {
        self.frame.orientation.get()
    }
    fn start_sound(&self, sound: &Rc<ThornSoundEvent>, time: u32) -> bool {
        self.stop_sound();
        if self.base.script.finished.get() {
            return true;
        }

        let offset = sound
            .start_time
            .get()
            .wrapping_sub(sound.base().event_time.get())
            .wrapping_add(time) as i32;
        let archetype = self.archetype.borrow().clone();
        if let Some(archetype) = archetype {
            if !archetype.is_streamed() {
                let parameters = PlayOptions::new();
                parameters.streamed.set(false);
                parameters.is3d.set(self.spatial.get());
                parameters.r#loop.set(sound.r#loop.get());
                parameters.offset_milliseconds.set(offset);
                let mut source = self.source.borrow().clone();
                Sound::play_instance(Some(&archetype), Some(&parameters), &mut source, false);
                *self.source.borrow_mut() = source;
            } else {
                let source = self.base.script.play_sound(sound, offset);
                *self.source.borrow_mut() = source;
            }
        }
        self.update_sound();
        true
    }
    fn stop_sound(&self) {
        if !self.is_background() {
            self.release();
        }
    }
    fn set_properties(
        &self,
        properties: ThornAudioProperties,
        property_mask: PropertySet<AudioPropertyIndex>,
    ) {
        if property_mask.contains(AudioPropertyIndex::Attenuation) {
            self.apply_attenuation(properties.attenuation);
        }
        if property_mask.contains(AudioPropertyIndex::Pan) {
            self.pan.set(properties.pan);
        }
        if property_mask.contains(AudioPropertyIndex::MinimumDistance) {
            self.min_distance.set(properties.minimum_distance);
        }
        if property_mask.contains(AudioPropertyIndex::MaximumDistance) {
            self.max_distance.set(properties.maximum_distance);
        }
        if property_mask.contains(AudioPropertyIndex::InsideConeAngle) {
            self.inner_angle.set(properties.inside_cone_angle);
        }
        if property_mask.contains(AudioPropertyIndex::OutsideConeAngle) {
            self.outer_angle.set(properties.outside_cone_angle);
        }
        if property_mask.contains(AudioPropertyIndex::OutsideConeAttenuation) {
            self.outer_attenuation
                .set(properties.outside_cone_attenuation);
        }
        if property_mask.contains(AudioPropertyIndex::ReverbMix) {
            self.reverb_mix.set(properties.reverb_mix);
        }
        self.update_sound();
    }
    fn get_properties(
        &self,
        mut properties: ThornAudioProperties,
        property_mask: PropertySet<AudioPropertyIndex>,
    ) -> ThornAudioProperties {
        if property_mask.contains(AudioPropertyIndex::Attenuation) {
            properties.attenuation = self.attenuation.get();
        }
        if property_mask.contains(AudioPropertyIndex::Pan) {
            properties.pan = self.pan.get();
        }
        if property_mask.contains(AudioPropertyIndex::MinimumDistance) {
            properties.minimum_distance = self.min_distance.get();
        }
        if property_mask.contains(AudioPropertyIndex::MaximumDistance) {
            properties.maximum_distance = self.max_distance.get();
        }
        if property_mask.contains(AudioPropertyIndex::InsideConeAngle) {
            properties.inside_cone_angle = self.inner_angle.get();
        }
        if property_mask.contains(AudioPropertyIndex::OutsideConeAngle) {
            properties.outside_cone_angle = self.outer_angle.get();
        }
        if property_mask.contains(AudioPropertyIndex::OutsideConeAttenuation) {
            properties.outside_cone_attenuation = self.outer_attenuation.get();
        }
        if property_mask.contains(AudioPropertyIndex::ReverbMix) {
            properties.reverb_mix = self.reverb_mix.get();
        }
        properties
    }
}
