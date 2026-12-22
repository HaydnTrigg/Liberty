use crate::common::SoundSource;
use liberty_audio::AudioSource;
use liberty_audio::AudioSourceBase;
use liberty_audio::AudioSourceRef;
use liberty_audio::SoundSourceState;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct AudioSourceAdapter {
    base: AudioSourceBase,
    source: Weak<dyn SoundSource>,
    playing: RefCell<Option<Rc<dyn SoundSource>>>,
}

impl AudioSourceAdapter {
    pub fn new_ref(source: Weak<dyn SoundSource>) -> AudioSourceRef {
        Rc::new(RefCell::new(Self {
            base: AudioSourceBase::default(),
            source,
            playing: RefCell::new(None),
        }))
    }
    pub fn source(&self) -> Option<Rc<dyn SoundSource>> {
        self.source.upgrade()
    }
}

impl AudioSource for AudioSourceAdapter {
    fn audio_source(&self) -> &AudioSourceBase {
        &self.base
    }
    fn audio_source_mut(&mut self) -> &mut AudioSourceBase {
        &mut self.base
    }
    fn describe(&mut self, state: &mut SoundSourceState) {
        if let Some(source) = self.source.upgrade() {
            source.describe(state);
        }
    }
    fn instance_started(&self) {
        if let Some(source) = self.source.upgrade() {
            self.playing.replace(Some(source.clone()));
            source.instance_started();
        }
    }
    fn instance_released(&self) {
        if let Some(source) = self.playing.take().or_else(|| self.source.upgrade()) {
            source.instance_released();
        }
    }
}
