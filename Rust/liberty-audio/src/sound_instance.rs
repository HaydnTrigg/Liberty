use std::cell::RefCell;
use std::rc::Rc;

use crate::{AudioSourceRef, SoundArchetypeRef, SoundEmitter, Voice};

pub(crate) type SoundInstanceRef = Rc<RefCell<SoundInstance>>;

pub(crate) struct SoundInstance {
    pub source: AudioSourceRef,
    pub source_index: i32,
    pub archetype: SoundArchetypeRef,
    pub voice: Voice,
    pub playing: bool,
    pub start_time: u32,
    pub frequency_ratio: f32,
    pub pan: f32,
    pub emitter: SoundEmitter,
}

impl SoundInstance {
    pub fn new(
        source: AudioSourceRef,
        archetype: SoundArchetypeRef,
        voice: Voice,
    ) -> SoundInstance {
        let mute_at_max_distance = archetype.borrow().mutes_at_max_distance();
        SoundInstance {
            source,
            source_index: 0,
            archetype,
            voice,
            playing: false,
            start_time: 0,
            frequency_ratio: 1.0,
            pan: 0.0,
            emitter: SoundEmitter {
                mute_at_max_distance,
                ..SoundEmitter::default()
            },
        }
    }

    pub fn dispose(&mut self) {
        self.voice.dispose();
    }
}
