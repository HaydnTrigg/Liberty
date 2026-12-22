use std::sync::Arc;

#[derive(Clone, Copy, Default, Debug, PartialEq, Eq)]
pub(crate) struct WaveFormatEx {
    pub format_tag: u16,
    pub channels: u16,
    pub samples_per_second: u32,
    pub average_bytes_per_second: u32,
    pub block_align: u16,
    pub bits_per_sample: u16,
}

impl WaveFormatEx {
    pub const PCM: u16 = 1;

    pub fn for_pcm(channels: i32, samples_per_second: i32, bits_per_sample: i32) -> WaveFormatEx {
        let block_align = channels * bits_per_sample / 8;
        WaveFormatEx {
            format_tag: WaveFormatEx::PCM,
            channels: channels as u16,
            samples_per_second: samples_per_second as u32,
            average_bytes_per_second: (samples_per_second * block_align) as u32,
            block_align: block_align as u16,
            bits_per_sample: bits_per_sample as u16,
        }
    }
}

#[derive(Clone)]
pub(crate) struct XAudio2Buffer {
    pub flags: u32,
    pub audio_bytes: u32,
    pub audio_data: Arc<[u8]>,
    pub play_begin: u32,
    pub play_length: u32,
    pub loop_begin: u32,
    pub loop_length: u32,
    pub loop_count: u32,
}

#[derive(Clone, Copy, Default, Debug)]
pub(crate) struct VoiceState {
    pub buffers_queued: u32,
    pub samples_played: u64,
}

#[derive(Clone, Copy, Default, Debug)]
pub(crate) struct VoiceDetails {
    pub input_channels: u32,
    pub input_sample_rate: u32,
}

#[derive(Clone, Copy, Default, Debug, PartialEq)]
pub(crate) struct ReverbParameters {
    pub wet_dry_mix: f32,
    pub reflections_delay: u32,
    pub reverb_delay: u8,
    pub rear_delay: u8,
    pub side_delay: u8,
    pub position_left: u8,
    pub position_right: u8,
    pub position_matrix_left: u8,
    pub position_matrix_right: u8,
    pub early_diffusion: u8,
    pub late_diffusion: u8,
    pub low_eq_gain: u8,
    pub low_eq_cutoff: u8,
    pub high_eq_gain: u8,
    pub high_eq_cutoff: u8,
    pub room_filter_frequency: f32,
    pub room_filter_main: f32,
    pub room_filter_high_frequency: f32,
    pub reflections_gain: f32,
    pub reverb_gain: f32,
    pub decay_time: f32,
    pub density: f32,
    pub room_size: f32,
    pub disable_late_field: i32,
}
