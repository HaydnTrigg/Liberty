use std::sync::atomic::{AtomicBool, Ordering};

use super::mixer::{MixerRef, VoiceHandle, lock};
use super::{ReverbParameters, VoiceDetails};

pub(crate) struct XAudio2Voice {
    mixer: MixerRef,
    handle: VoiceHandle,
    alive: AtomicBool,
}

impl XAudio2Voice {
    pub(crate) fn new(mixer: MixerRef, handle: VoiceHandle) -> XAudio2Voice {
        XAudio2Voice {
            mixer,
            handle,
            alive: AtomicBool::new(true),
        }
    }

    pub(crate) fn handle(&self) -> VoiceHandle {
        self.handle
    }

    pub(crate) fn mixer(&self) -> &MixerRef {
        &self.mixer
    }

    pub(crate) fn alive(&self) -> bool {
        self.alive.load(Ordering::Acquire)
    }

    pub fn get_voice_details(&self) -> VoiceDetails {
        lock(&self.mixer).voice_details(self.handle)
    }

    pub fn set_effect_parameters(&self, effect_index: u32, parameters: &ReverbParameters) {
        if self.alive() {
            lock(&self.mixer).set_effect_parameters(self.handle, effect_index, parameters);
        }
    }

    pub fn set_volume(&self, volume: f32) {
        if self.alive() {
            lock(&self.mixer).set_volume(self.handle, volume);
        }
    }

    pub fn set_output_matrix(
        &self,
        destination: &XAudio2Voice,
        source_channels: u32,
        destination_channels: u32,
        levels: &[f32],
    ) {
        if levels.len() < (source_channels * destination_channels) as usize {
            panic!("a level for each pair of channels");
        }
        if self.alive() {
            lock(&self.mixer).set_output_matrix(
                self.handle,
                destination.handle,
                source_channels,
                destination_channels,
                levels,
            );
        }
    }

    pub fn destroy_voice(&self) {
        if self.alive.swap(false, Ordering::AcqRel) {
            lock(&self.mixer).destroy_voice(self.handle);
        }
    }
}
