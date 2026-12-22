use crate::audio::ClientSoundManager;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::ArchetypeClientSoundArchetypeBase;
use crate::common::ArchetypeClientVoiceArchetype;
use crate::common::ArchetypeClientVoiceMessageArchetype;
use crate::common::ArchetypeClientVoiceMessageArchetypeBase;
use crate::common::SoundClass;
use liberty_audio::SoundArchetypeRef;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct VoiceMessage {
    pub this: Weak<Self>,
    pub base: ArchetypeClientVoiceMessageArchetypeBase,
    pub loaded: RefCell<Option<SoundArchetypeRef>>,
    pub voice: RefCell<Rc<dyn ArchetypeClientVoiceArchetype>>,
    pub priority: Cell<i8>,
    pub attenuation: Cell<i8>,
    pub reference_count: Cell<i16>,
}

impl VoiceMessage {
    pub fn new(voice: Rc<dyn ArchetypeClientVoiceArchetype>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ArchetypeClientVoiceMessageArchetypeBase::new(),
            loaded: RefCell::new(None),
            voice: RefCell::new(voice),
            priority: Cell::new(0),
            attenuation: Cell::new(0),
            reference_count: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<VoiceMessage>) {
        self.base.base.nickname.set(other.base.base.nickname.get());
        *self.loaded.borrow_mut() = other.loaded.borrow().clone();
        *self.voice.borrow_mut() = other.voice.borrow().clone();
        self.priority.set(other.priority.get());
        self.attenuation.set(other.attenuation.get());
        self.reference_count.set(other.reference_count.get());
    }
}

impl ArchetypeClientSoundArchetype for VoiceMessage {
    fn archetype_client_sound_archetype_base(&self) -> &ArchetypeClientSoundArchetypeBase {
        &self.base.base
    }
    fn archetype_client_sound_archetype_rc(&self) -> Rc<dyn ArchetypeClientSoundArchetype> {
        self.rc()
    }
    fn get_loaded(&self) -> Option<SoundArchetypeRef> {
        self.loaded.borrow().clone()
    }
    fn get_file(&self) -> String {
        let voice = self.voice.borrow().clone();
        voice.get_file(self.base.base.nickname.get().id)
    }
    fn get_sound_type(&self) -> SoundClass {
        SoundClass::Voice
    }
    fn add_ref(&self) -> bool {
        if self.loaded.borrow().is_none() {
            let voice = self.voice.borrow().clone();
            let archive = voice.open();
            let loaded = ArchetypeClientSoundArchetypeBase::load(
                &(self.rc() as Rc<dyn ArchetypeClientSoundArchetype>),
                archive.as_ref(),
            );
            *self.loaded.borrow_mut() = loaded;
        }

        self.reference_count
            .set(self.reference_count.get().wrapping_add(1));
        self.loaded.borrow().is_some()
    }
    fn release(&self) -> i32 {
        if self.reference_count.get() != 0 {
            self.reference_count
                .set(self.reference_count.get().wrapping_sub(1));
        }

        if self.reference_count.get() <= 0 {
            let loaded = self.loaded.borrow().clone();
            if let Some(loaded) = loaded {
                ClientSoundManager::current().destroy_archetype(&loaded);
                *self.loaded.borrow_mut() = None;
            }
        }

        i32::from(self.reference_count.get())
    }
    fn get_reference_count(&self) -> i32 {
        i32::from(self.reference_count.get())
    }
    fn get_attenuation(&self) -> i32 {
        i32::from(self.attenuation.get())
    }
    fn get_min_distance(&self) -> f32 {
        -1.0
    }
    fn get_max_distance(&self) -> f32 {
        -1.0
    }
    fn is_streamed(&self) -> bool {
        false
    }
    fn is2d_sound(&self) -> bool {
        true
    }
    fn get_pitch(&self) -> f32 {
        0.0
    }
    fn get_lod_sound(&self) -> Option<Rc<dyn ArchetypeClientSoundArchetype>> {
        Some(self.rc())
    }
    fn get_priority(&self) -> i32 {
        i32::from(self.priority.get())
    }
}

impl ArchetypeClientVoiceMessageArchetype for VoiceMessage {
    fn archetype_client_voice_message_archetype_base(
        &self,
    ) -> &ArchetypeClientVoiceMessageArchetypeBase {
        &self.base
    }
    fn archetype_client_voice_message_archetype_rc(
        &self,
    ) -> Rc<dyn ArchetypeClientVoiceMessageArchetype> {
        self.rc()
    }
}
