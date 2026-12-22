use std::ops::Deref;
use std::sync::Arc;

use super::mixer::{E_INVALIDARG, lock};
use super::{VoiceState, XAudio2Buffer, XAudio2Library, XAudio2Voice};

pub(crate) struct SourceVoice {
    voice: XAudio2Voice,
}

impl Deref for SourceVoice {
    type Target = XAudio2Voice;

    fn deref(&self) -> &XAudio2Voice {
        &self.voice
    }
}

impl SourceVoice {
    pub(crate) fn new(voice: XAudio2Voice) -> SourceVoice {
        SourceVoice { voice }
    }

    pub fn start(&self) {
        if self.alive() {
            lock(self.mixer()).start(self.handle());
        }
    }

    pub fn stop(&self) {
        if self.alive() {
            lock(self.mixer()).stop(self.handle());
        }
    }

    pub fn submit_source_buffer(
        &self,
        samples: &Arc<[u8]>,
        bytes: u32,
        flags: u32,
        play_begin: u32,
        loop_length: u32,
        loop_count: u32,
    ) -> i32 {
        if bytes as u64 > samples.len() as u64 {
            return E_INVALIDARG;
        }
        if !self.alive() {
            return E_INVALIDARG;
        }
        let buffer = XAudio2Buffer {
            flags,
            audio_bytes: bytes,
            audio_data: samples.clone(),
            play_begin,
            play_length: 0,
            loop_begin: 0,
            loop_length,
            loop_count,
        };
        lock(self.mixer()).submit_source_buffer(self.handle(), buffer)
    }

    pub fn flush_source_buffers(&self) {
        if self.alive() {
            lock(self.mixer()).flush_source_buffers(self.handle());
        }
    }

    pub fn get_state(&self, flags: u32) -> VoiceState {
        if !self.alive() {
            return VoiceState::default();
        }
        let mut state = lock(self.mixer()).state(self.handle());
        if flags & XAudio2Library::VOICE_NO_SAMPLES_PLAYED != 0 {
            state.samples_played = 0;
        }
        state
    }

    pub fn set_frequency_ratio(&self, ratio: f32) {
        if self.alive() {
            lock(self.mixer()).set_frequency_ratio(self.handle(), ratio);
        }
    }
}
