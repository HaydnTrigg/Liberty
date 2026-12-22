use std::cell::RefCell;
use std::rc::Rc;

use crate::{SoundInstanceRef, SoundSourceState};

pub type AudioSourceRef = Rc<RefCell<dyn AudioSource>>;

#[derive(Default)]
pub struct AudioSourceBase {
    pub(crate) instance: Option<SoundInstanceRef>,
}

pub trait AudioSource {
    fn audio_source(&self) -> &AudioSourceBase;

    fn audio_source_mut(&mut self) -> &mut AudioSourceBase;

    fn describe(&mut self, state: &mut SoundSourceState);

    fn instance_started(&self);

    fn instance_released(&self);
}
