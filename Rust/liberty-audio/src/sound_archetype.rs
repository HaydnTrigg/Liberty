use std::cell::RefCell;
use std::rc::Rc;
use std::sync::Arc;

use liberty_platform::{FloatConversion, Log};

use crate::decoding::{Mp3Decoder, WaveFile};
use crate::{ArchetypeOptions, SourcePcm};

pub type SoundArchetypeRef = Rc<RefCell<SoundArchetype>>;

pub struct SoundArchetype {
    channels: i32,
    bits_per_sample: i32,
    samples_per_second: i32,
    samples: Arc<[u8]>,
    sample_count: i32,
    pub(crate) destroyed: bool,
    pub(crate) name: String,
    duration_milliseconds: u32,
    options: ArchetypeOptions,
    is_3d: bool,
    is_pan: bool,
    mutes_at_max_distance: bool,
    base_attenuation: f32,
}

impl SoundArchetype {
    pub const MAX_PITCH: f32 = 100.0;
    pub(crate) const MIN_FREQUENCY: u32 = 100;
    const MIN_BYTES: i32 = 4;
    const MAX_BYTES: i32 = 0x0FFFFFFF;

    pub fn channels(&self) -> i32 {
        self.channels
    }

    pub fn bits_per_sample(&self) -> i32 {
        self.bits_per_sample
    }

    pub fn samples_per_second(&self) -> i32 {
        self.samples_per_second
    }

    pub fn frame_bytes(&self) -> i32 {
        self.channels * self.bits_per_sample / 8
    }

    pub(crate) fn samples(&self) -> &Arc<[u8]> {
        &self.samples
    }

    pub fn sample_count(&self) -> i32 {
        self.sample_count
    }

    pub fn destroyed(&self) -> bool {
        self.destroyed
    }

    pub fn name(&self) -> &str {
        &self.name
    }

    pub fn duration_milliseconds(&self) -> u32 {
        self.duration_milliseconds
    }

    pub fn options(&self) -> ArchetypeOptions {
        self.options
    }

    pub fn is_3d(&self) -> bool {
        self.is_3d
    }

    pub fn is_pan(&self) -> bool {
        self.is_pan
    }

    pub fn has_frequency_control(&self) -> bool {
        self.options.has_frequency_control
    }

    pub fn mutes_at_max_distance(&self) -> bool {
        self.mutes_at_max_distance
    }

    pub fn base_attenuation(&self) -> f32 {
        self.base_attenuation
    }

    pub fn set_base_attenuation(&mut self, value: f32) {
        self.base_attenuation = value.clamp(-100.0, 0.0);
    }

    pub fn duration(&self, pitch: f32) -> u32 {
        FloatConversion::double_to_long(
            self.duration_milliseconds as f64 / SoundArchetype::pitch_factor(pitch),
        ) as u32
    }

    pub(crate) fn pitch_factor(pitch: f32) -> f64 {
        2.0f64.powf(
            (pitch.clamp(-SoundArchetype::MAX_PITCH, SoundArchetype::MAX_PITCH) * 0.01f32) as f64,
        )
    }

    pub(crate) fn create(
        file: &[u8],
        options: ArchetypeOptions,
        three_d_by_default: bool,
        name: &str,
    ) -> Option<SoundArchetypeRef> {
        let wave = WaveFile::open(file, name)?;
        let mut channels = wave.channels;
        let mut bits = wave.bits_per_sample;
        let mut rate = wave.samples_per_second;
        let mut pcm: Vec<u8>;
        let mut pcm_slice: &[u8] = wave.data(file);
        if wave.format_tag == WaveFile::MP3_FORMAT {
            let Some(samples) = Mp3Decoder::decode_all(pcm_slice, &mut channels, &mut rate) else {
                WaveFile::failed(name, "no MPEG Layer III frame");
                return None;
            };
            bits = SourcePcm::SAMPLE_BITS;
            pcm = Vec::new();
            for sample in SoundArchetype::trim(&samples, channels, &wave) {
                pcm.extend_from_slice(&sample.to_le_bytes());
            }
            pcm_slice = &pcm;
        }
        let length = pcm_slice.len() as i32;
        if !(channels == 1 || channels == SourcePcm::MAX_CHANNELS)
            || !(bits == 8 || bits == SourcePcm::SAMPLE_BITS)
            || (rate as i64) < SoundArchetype::MIN_FREQUENCY as i64
            || !(SoundArchetype::MIN_BYTES..=SoundArchetype::MAX_BYTES).contains(&length)
        {
            Log::warning(&format!("SoundMgr:Couldn't load wav file <{name}>."));
            return None;
        }
        let frame_bytes = channels * bits / 8;
        let sample_count = length / frame_bytes;

        if options.is_3d && options.is_pan {
            Log::warning("SoundMgr:Archetype requested 3D and Pan controls, disabling pan.");
        }
        let is_3d = options.is_3d || (three_d_by_default && !options.is_pan);

        let pinned: Arc<[u8]> = Arc::from(&pcm_slice[..(sample_count * frame_bytes) as usize]);
        let duration_milliseconds =
            (1000u64 * sample_count as u32 as u64 / rate as u32 as u64) as u32;
        Some(Rc::new(RefCell::new(SoundArchetype {
            channels,
            bits_per_sample: bits,
            samples_per_second: rate,
            samples: pinned,
            sample_count,
            destroyed: false,
            name: name.to_string(),
            duration_milliseconds,
            options,
            is_3d,
            is_pan: !is_3d,
            mutes_at_max_distance: options.mutes_at_max_distance && is_3d,
            base_attenuation: 0.0,
        })))
    }

    fn trim<'a>(mut pcm: &'a [i16], channels: i32, wave: &WaveFile) -> &'a [i16] {
        let mut frames = pcm.len() as i32 / channels;
        let trim = wave.trim_samples.unwrap_or(-1);
        if trim > 0 && trim < frames {
            pcm = &pcm[(trim * channels) as usize..];
            frames -= trim;
        }
        let length = wave.fact_samples.unwrap_or(-1);
        if length > 0 && frames > length {
            &pcm[..(length * channels) as usize]
        } else {
            pcm
        }
    }
}
