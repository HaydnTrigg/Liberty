use super::{ReverbEffect, XAudio2};

pub(crate) struct XAudio2Library;

impl XAudio2Library {
    pub const END_OF_STREAM: u32 = 0x0040;

    pub const VOICE_NO_SAMPLES_PLAYED: u32 = 0x0100;

    pub const LOOP_INFINITE: u32 = 255;

    pub const DEFAULT_SAMPLE_RATE: u32 = 0;

    pub const MAX_AUDIO_CHANNELS: i32 = 64;

    pub const MIN_FREQUENCY_RATIO: f32 = 1.0 / 1024.0;

    pub const MAX_FREQUENCY_RATIO: f32 = 4.0;

    pub fn create() -> Option<XAudio2> {
        Some(XAudio2::new())
    }

    pub fn create_reverb() -> Option<ReverbEffect> {
        Some(ReverbEffect::new())
    }
}
