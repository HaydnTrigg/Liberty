use std::sync::Arc;

use crate::decoding::StreamDecoder;
use crate::interop::mixer::{MixerRef, lock};
use crate::interop::output;
use crate::{ArchetypeOptions, AudioEngine, SoundArchetype};

pub struct DecodedPcm {
    pub channels: i32,
    pub bits_per_sample: i32,
    pub samples_per_second: i32,
    pub bytes: Vec<u8>,
}

pub fn start_offline(muted: bool, channels: u32, sample_rate: u32) -> bool {
    output::set_offline(Some((channels, sample_rate)));
    let started = AudioEngine::start(muted);
    if !started {
        output::set_offline(None);
    }
    started
}

pub fn stop_offline() {
    AudioEngine::stop();
    output::set_offline(None);
}

fn mixer() -> Option<MixerRef> {
    AudioEngine::current()?.xaudio2().mixer_for_testing()
}

pub fn output_format() -> Option<(u32, u32)> {
    let mixer = mixer()?;
    let mixer = lock(&mixer);
    Some((mixer.channels(), mixer.sample_rate()))
}

pub fn render(frames: usize) -> Vec<f32> {
    let Some(mixer) = mixer() else {
        return Vec::new();
    };
    let mut mixer = lock(&mixer);
    let mut output = vec![0.0; frames * mixer.channels() as usize];
    mixer.render(&mut output);
    output
}

pub fn set_capture(capture: bool) {
    if let Some(mixer) = mixer() {
        lock(&mixer).set_capture(capture);
    }
}

pub fn take_capture() -> Vec<f32> {
    match mixer() {
        Some(mixer) => lock(&mixer).take_capture(),
        None => Vec::new(),
    }
}

pub fn decode_archetype(file: &[u8], name: &str) -> Option<DecodedPcm> {
    let archetype = SoundArchetype::create(
        file,
        ArchetypeOptions::new(true, false, true, true),
        true,
        name,
    )?;
    let archetype = archetype.borrow();
    Some(DecodedPcm {
        channels: archetype.channels(),
        bits_per_sample: archetype.bits_per_sample(),
        samples_per_second: archetype.samples_per_second(),
        bytes: archetype.samples().to_vec(),
    })
}

pub fn decode_stream(file: Vec<u8>, name: &str, chunk_bytes: usize) -> Option<DecodedPcm> {
    let mut decoder = StreamDecoder::open(Arc::from(file), name)?;
    let mut bytes = Vec::new();
    let mut buffer = vec![0u8; chunk_bytes];
    loop {
        let read = decoder.read(&mut buffer) as usize;
        bytes.extend_from_slice(&buffer[..read]);
        if decoder.ended() || read == 0 {
            break;
        }
    }
    Some(DecodedPcm {
        channels: decoder.channels(),
        bits_per_sample: decoder.bits_per_sample(),
        samples_per_second: decoder.samples_per_second(),
        bytes,
    })
}
