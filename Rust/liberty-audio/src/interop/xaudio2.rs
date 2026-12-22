use std::sync::{Arc, Mutex};

use liberty_platform::interop::HResult;

use super::mixer::{Mixer, MixerRef, VoiceHandle, XAUDIO2_E_INVALID_CALL, lock};
use super::output::{self, Output};
use super::{MasteringVoice, ReverbEffect, SourceVoice, WaveFormatEx, XAudio2Voice};

const MAX_SENDS: usize = 2;

pub(crate) struct XAudio2 {
    mixer: Mutex<Option<MixerRef>>,
    output: Mutex<Option<Output>>,
}

impl XAudio2 {
    pub(crate) fn new() -> XAudio2 {
        XAudio2 {
            mixer: Mutex::new(None),
            output: Mutex::new(None),
        }
    }

    fn mixer(&self) -> Option<MixerRef> {
        self.mixer
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .clone()
    }

    pub fn create_source_voice(
        &self,
        format: &WaveFormatEx,
        max_frequency_ratio: f32,
        sends: &[&XAudio2Voice],
    ) -> Option<SourceVoice> {
        if sends.len() > MAX_SENDS {
            panic!("at most 2 sends");
        }
        let handles: Vec<VoiceHandle> = sends.iter().map(|send| send.handle()).collect();
        let mixer = self.mixer();
        let result = match &mixer {
            Some(mixer) => lock(mixer).create_source_voice(format, max_frequency_ratio, &handles),
            None => Err(XAUDIO2_E_INVALID_CALL),
        };
        let code = result.err().unwrap_or(HResult::OK);
        let text = format!(
            "CreateSourceVoice({} channels, {} Hz, {} bits)",
            format.channels, format.samples_per_second, format.bits_per_sample
        );
        if !HResult::check(code, &text) {
            return None;
        }
        Some(SourceVoice::new(XAudio2Voice::new(mixer?, result.ok()?)))
    }

    pub fn create_submix_voice(
        &self,
        input_channels: u32,
        input_sample_rate: u32,
        effect: ReverbEffect,
        effect_output_channels: u32,
    ) -> Option<XAudio2Voice> {
        let mixer = self.mixer();
        let result = match &mixer {
            Some(mixer) if effect_output_channels == input_channels => {
                lock(mixer).create_submix_voice(input_channels, input_sample_rate, Some(effect))
            }
            _ => Err(XAUDIO2_E_INVALID_CALL),
        };
        if !HResult::check(result.err().unwrap_or(HResult::OK), "CreateSubmixVoice") {
            return None;
        }
        Some(XAudio2Voice::new(mixer?, result.ok()?))
    }

    pub fn create_mastering_voice(
        &self,
        input_channels: u32,
        input_sample_rate: u32,
    ) -> Option<MasteringVoice> {
        let format = output::default_format();
        let created = match format {
            Some((device_channels, device_rate)) if self.mixer().is_none() => {
                let channels = if input_channels != 0 {
                    input_channels
                } else {
                    device_channels
                };
                let rate = if input_sample_rate != 0 {
                    input_sample_rate
                } else {
                    device_rate
                };
                let mixer: MixerRef = Arc::new(Mutex::new(Mixer::new(channels, rate)));
                output::open(&mixer, device_channels, rate).map(|opened| (mixer, opened, channels))
            }
            _ => None,
        };
        let code = if created.is_some() {
            HResult::OK
        } else {
            HResult::FAIL
        };
        if !HResult::check(code, "CreateMasteringVoice") {
            return None;
        }
        let (mixer, opened, channels) = created?;
        *self
            .mixer
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner()) = Some(mixer.clone());
        *self
            .output
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner()) = Some(opened);
        Some(MasteringVoice::new(
            XAudio2Voice::new(mixer, VoiceHandle::Master),
            channels,
        ))
    }

    #[cfg(feature = "testing")]
    pub(crate) fn mixer_for_testing(&self) -> Option<MixerRef> {
        self.mixer()
    }

    pub fn dispose(&self) {
        let output = self
            .output
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .take();
        drop(output);
        self.mixer
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .take();
    }
}
