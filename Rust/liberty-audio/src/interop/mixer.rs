use std::collections::VecDeque;
use std::sync::{Arc, Mutex, MutexGuard};

use super::reverb_effect::ReverbEffect;
use super::{
    ReverbParameters, VoiceDetails, VoiceState, WaveFormatEx, XAudio2Buffer, XAudio2Library,
};

pub(crate) const E_INVALIDARG: i32 = 0x80070057_u32 as i32;
pub(crate) const XAUDIO2_E_INVALID_CALL: i32 = 0x88960001_u32 as i32;

const BLOCK_FRAMES: usize = 256;
const MAX_SOURCE_CHANNELS: usize = 2;
const MAX_QUEUED_BUFFERS: usize = 64;
const MIN_SAMPLE_RATE: u32 = 1000;
const MAX_SAMPLE_RATE: u32 = 200000;
const MAX_BUFFER_BYTES: u32 = 0x8000_0000;
const MAX_FREQUENCY_RATIO_LIMIT: f32 = 1024.0;

pub(crate) type MixerRef = Arc<Mutex<Mixer>>;

pub(crate) fn lock(mixer: &MixerRef) -> MutexGuard<'_, Mixer> {
    mixer
        .lock()
        .unwrap_or_else(|poisoned| poisoned.into_inner())
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub(crate) enum VoiceHandle {
    Master,
    Source(usize),
    Submix(usize),
}

struct OutputSend {
    target: VoiceHandle,
    destination_channels: usize,
    matrix: Vec<f32>,
    applied: Vec<f32>,
}

impl OutputSend {
    fn new(target: VoiceHandle, source_channels: usize, destination_channels: usize) -> OutputSend {
        let matrix = default_matrix(source_channels, destination_channels);
        OutputSend {
            target,
            destination_channels,
            applied: vec![f32::NAN; matrix.len()],
            matrix,
        }
    }
}

fn default_matrix(source_channels: usize, destination_channels: usize) -> Vec<f32> {
    let mut matrix = vec![0.0; source_channels * destination_channels];
    if source_channels == destination_channels {
        for channel in 0..source_channels {
            matrix[channel * source_channels + channel] = 1.0;
        }
    } else if source_channels == 1 {
        matrix[..destination_channels.min(2)].fill(1.0);
    } else if destination_channels == 1 {
        matrix[..source_channels].fill(1.0 / source_channels as f32);
    } else {
        for source in 0..source_channels.min(destination_channels) {
            matrix[source * source_channels + source] = 1.0;
        }
    }
    matrix
}

struct QueuedBuffer {
    buffer: XAudio2Buffer,
    cursor: u32,
    play_end: u32,
    loop_begin: u32,
    loop_end: u32,
    loops_left: u32,
}

struct SourceState {
    format: WaveFormatEx,
    max_frequency_ratio: f32,
    frequency_ratio: f32,
    volume: f32,
    running: bool,
    queue: VecDeque<QueuedBuffer>,
    samples_played: u64,
    sends: Vec<OutputSend>,
    previous: [f32; MAX_SOURCE_CHANNELS],
    current: [f32; MAX_SOURCE_CHANNELS],
    fraction: f64,
}

impl SourceState {
    fn pull(&mut self) -> bool {
        let channels = self.format.channels as usize;
        let Some(front) = self.queue.front_mut() else {
            return false;
        };
        let block_align = self.format.block_align as usize;
        let offset = front.cursor as usize * block_align;
        let data = &front.buffer.audio_data;
        for channel in 0..channels {
            self.current[channel] = if self.format.bits_per_sample == 8 {
                (data[offset + channel] as f32 - 128.0) / 128.0
            } else {
                let index = offset + channel * 2;
                i16::from_le_bytes([data[index], data[index + 1]]) as f32 / 32768.0
            };
        }
        if channels == 1 {
            self.current[1] = self.current[0];
        }
        front.cursor += 1;
        self.samples_played += 1;
        if front.loops_left > 0 && front.cursor >= front.loop_end {
            front.cursor = front.loop_begin;
            if front.loops_left != XAudio2Library::LOOP_INFINITE {
                front.loops_left -= 1;
            }
        } else if front.cursor >= front.play_end {
            let end_of_stream = front.buffer.flags & XAudio2Library::END_OF_STREAM != 0;
            self.queue.pop_front();
            if end_of_stream {
                self.samples_played = 0;
            }
        }
        true
    }

    fn render(&mut self, frames: usize, output_rate: u32, samples: &mut [f32]) -> bool {
        if !self.running {
            return false;
        }
        if self.queue.is_empty()
            && self.previous == [0.0; MAX_SOURCE_CHANNELS]
            && self.current == [0.0; MAX_SOURCE_CHANNELS]
        {
            return false;
        }
        let channels = self.format.channels as usize;
        let step = self.format.samples_per_second as f64 * self.frequency_ratio as f64
            / output_rate as f64;
        for frame in 0..frames {
            while self.fraction >= 1.0 {
                self.previous = self.current;
                if !self.pull() {
                    self.current = [0.0; MAX_SOURCE_CHANNELS];
                }
                self.fraction -= 1.0;
            }
            let fraction = self.fraction as f32;
            for channel in 0..channels {
                samples[frame * channels + channel] = self.previous[channel]
                    + (self.current[channel] - self.previous[channel]) * fraction;
            }
            self.fraction += step;
        }
        true
    }
}

struct SubmixState {
    channels: usize,
    volume: f32,
    effect: Option<ReverbEffect>,
    input: Vec<f32>,
    sends: Vec<OutputSend>,
}

pub(crate) struct Mixer {
    channels: usize,
    sample_rate: u32,
    master_volume: f32,
    applied_master_volume: f32,
    sources: Vec<Option<SourceState>>,
    submixes: Vec<Option<SubmixState>>,
    mix: Vec<f32>,
    scratch: Vec<f32>,
    #[cfg(feature = "testing")]
    capture: Option<Vec<f32>>,
}

fn mix_into(
    destination: &mut [f32],
    destination_channels: usize,
    source: &[f32],
    source_channels: usize,
    frames: usize,
    send: &mut OutputSend,
    volume: f32,
) {
    for destination_channel in 0..destination_channels {
        for source_channel in 0..source_channels {
            let index = destination_channel * source_channels + source_channel;
            let target = send.matrix[index] * volume;
            let start = if send.applied[index].is_nan() {
                target
            } else {
                send.applied[index]
            };
            send.applied[index] = target;
            if start == 0.0 && target == 0.0 {
                continue;
            }
            let delta = (target - start) / frames as f32;
            for frame in 0..frames {
                let gain = start + delta * (frame + 1) as f32;
                destination[frame * destination_channels + destination_channel] +=
                    source[frame * source_channels + source_channel] * gain;
            }
        }
    }
}

impl Mixer {
    pub fn new(channels: u32, sample_rate: u32) -> Mixer {
        let channels = channels.max(1) as usize;
        Mixer {
            channels,
            sample_rate,
            master_volume: 1.0,
            applied_master_volume: 1.0,
            sources: Vec::new(),
            submixes: Vec::new(),
            mix: vec![0.0; BLOCK_FRAMES * channels],
            scratch: vec![0.0; BLOCK_FRAMES * MAX_SOURCE_CHANNELS],
            #[cfg(feature = "testing")]
            capture: None,
        }
    }

    pub fn channels(&self) -> u32 {
        self.channels as u32
    }

    #[cfg(feature = "testing")]
    pub fn sample_rate(&self) -> u32 {
        self.sample_rate
    }

    fn channels_of(&self, handle: VoiceHandle) -> Option<usize> {
        match handle {
            VoiceHandle::Master => Some(self.channels),
            VoiceHandle::Source(index) => self
                .sources
                .get(index)?
                .as_ref()
                .map(|source| source.format.channels as usize),
            VoiceHandle::Submix(index) => self
                .submixes
                .get(index)?
                .as_ref()
                .map(|submix| submix.channels),
        }
    }

    pub fn create_source_voice(
        &mut self,
        format: &WaveFormatEx,
        max_frequency_ratio: f32,
        sends: &[VoiceHandle],
    ) -> Result<VoiceHandle, i32> {
        let channels = format.channels as usize;
        let valid = format.format_tag == WaveFormatEx::PCM
            && (1..=MAX_SOURCE_CHANNELS).contains(&channels)
            && (format.bits_per_sample == 8 || format.bits_per_sample == 16)
            && format.block_align as usize == channels * format.bits_per_sample as usize / 8
            && format.average_bytes_per_second
                == format.samples_per_second * format.block_align as u32
            && (MIN_SAMPLE_RATE..=MAX_SAMPLE_RATE).contains(&format.samples_per_second)
            && (XAudio2Library::MIN_FREQUENCY_RATIO..=MAX_FREQUENCY_RATIO_LIMIT)
                .contains(&max_frequency_ratio);
        if !valid {
            return Err(XAUDIO2_E_INVALID_CALL);
        }
        let mut outputs = Vec::with_capacity(sends.len());
        for &target in sends {
            let destination_channels = self.channels_of(target).ok_or(E_INVALIDARG)?;
            outputs.push(OutputSend::new(target, channels, destination_channels));
        }
        let state = SourceState {
            format: *format,
            max_frequency_ratio,
            frequency_ratio: 1.0,
            volume: 1.0,
            running: false,
            queue: VecDeque::new(),
            samples_played: 0,
            sends: outputs,
            previous: [0.0; MAX_SOURCE_CHANNELS],
            current: [0.0; MAX_SOURCE_CHANNELS],
            fraction: 1.0,
        };
        let index = match self.sources.iter().position(Option::is_none) {
            Some(free) => {
                self.sources[free] = Some(state);
                free
            }
            None => {
                self.sources.push(Some(state));
                self.sources.len() - 1
            }
        };
        Ok(VoiceHandle::Source(index))
    }

    pub fn create_submix_voice(
        &mut self,
        input_channels: u32,
        input_sample_rate: u32,
        effect: Option<ReverbEffect>,
    ) -> Result<VoiceHandle, i32> {
        if input_channels != 1 || input_sample_rate != self.sample_rate {
            return Err(XAUDIO2_E_INVALID_CALL);
        }
        let mut effect = effect;
        if let Some(effect) = &mut effect {
            effect.initialize(self.sample_rate);
        }
        let state = SubmixState {
            channels: input_channels as usize,
            volume: 1.0,
            effect,
            input: vec![0.0; BLOCK_FRAMES * input_channels as usize],
            sends: vec![OutputSend::new(
                VoiceHandle::Master,
                input_channels as usize,
                self.channels,
            )],
        };
        self.submixes.push(Some(state));
        Ok(VoiceHandle::Submix(self.submixes.len() - 1))
    }

    fn source(&mut self, handle: VoiceHandle) -> Option<&mut SourceState> {
        match handle {
            VoiceHandle::Source(index) => self.sources.get_mut(index)?.as_mut(),
            _ => None,
        }
    }

    pub fn voice_details(&self, handle: VoiceHandle) -> VoiceDetails {
        VoiceDetails {
            input_channels: self.channels_of(handle).unwrap_or(0) as u32,
            input_sample_rate: match handle {
                VoiceHandle::Source(index) => self
                    .sources
                    .get(index)
                    .and_then(Option::as_ref)
                    .map_or(0, |source| source.format.samples_per_second),
                _ => self.sample_rate,
            },
        }
    }

    pub fn set_effect_parameters(
        &mut self,
        handle: VoiceHandle,
        effect_index: u32,
        parameters: &ReverbParameters,
    ) -> i32 {
        let VoiceHandle::Submix(index) = handle else {
            return E_INVALIDARG;
        };
        match self
            .submixes
            .get_mut(index)
            .and_then(Option::as_mut)
            .and_then(|submix| submix.effect.as_mut())
        {
            Some(effect) if effect_index == 0 => {
                if effect.set_parameters(parameters) {
                    0
                } else {
                    E_INVALIDARG
                }
            }
            _ => E_INVALIDARG,
        }
    }

    pub fn set_volume(&mut self, handle: VoiceHandle, volume: f32) -> i32 {
        if !volume.is_finite() {
            return E_INVALIDARG;
        }
        match handle {
            VoiceHandle::Master => self.master_volume = volume,
            VoiceHandle::Source(index) => {
                match self.sources.get_mut(index).and_then(Option::as_mut) {
                    Some(source) => source.volume = volume,
                    None => return XAUDIO2_E_INVALID_CALL,
                }
            }
            VoiceHandle::Submix(index) => {
                match self.submixes.get_mut(index).and_then(Option::as_mut) {
                    Some(submix) => submix.volume = volume,
                    None => return XAUDIO2_E_INVALID_CALL,
                }
            }
        }
        0
    }

    pub fn set_output_matrix(
        &mut self,
        handle: VoiceHandle,
        destination: VoiceHandle,
        source_channels: u32,
        destination_channels: u32,
        levels: &[f32],
    ) -> i32 {
        let sends = match handle {
            VoiceHandle::Source(index) => self
                .sources
                .get_mut(index)
                .and_then(Option::as_mut)
                .map(|source| (&mut source.sends, source.format.channels as u32)),
            VoiceHandle::Submix(index) => self
                .submixes
                .get_mut(index)
                .and_then(Option::as_mut)
                .map(|submix| (&mut submix.sends, submix.channels as u32)),
            VoiceHandle::Master => None,
        };
        let Some((sends, channels)) = sends else {
            return XAUDIO2_E_INVALID_CALL;
        };
        let Some(send) = sends.iter_mut().find(|send| send.target == destination) else {
            return E_INVALIDARG;
        };
        if source_channels != channels
            || destination_channels as usize != send.destination_channels
            || levels
                .iter()
                .take((source_channels * destination_channels) as usize)
                .any(|level| !level.is_finite())
        {
            return E_INVALIDARG;
        }
        let count = send.matrix.len();
        send.matrix.copy_from_slice(&levels[..count]);
        0
    }

    pub fn destroy_voice(&mut self, handle: VoiceHandle) {
        match handle {
            VoiceHandle::Source(index) => {
                if let Some(slot) = self.sources.get_mut(index) {
                    *slot = None;
                }
            }
            VoiceHandle::Submix(index) => {
                if let Some(slot) = self.submixes.get_mut(index) {
                    *slot = None;
                }
                for source in self.sources.iter_mut().flatten() {
                    source.sends.retain(|send| send.target != handle);
                }
            }
            VoiceHandle::Master => {
                self.sources.clear();
                self.submixes.clear();
            }
        }
    }

    pub fn start(&mut self, handle: VoiceHandle) -> i32 {
        match self.source(handle) {
            Some(source) => {
                source.running = true;
                0
            }
            None => XAUDIO2_E_INVALID_CALL,
        }
    }

    pub fn stop(&mut self, handle: VoiceHandle) -> i32 {
        match self.source(handle) {
            Some(source) => {
                source.running = false;
                0
            }
            None => XAUDIO2_E_INVALID_CALL,
        }
    }

    pub fn submit_source_buffer(&mut self, handle: VoiceHandle, buffer: XAudio2Buffer) -> i32 {
        let Some(source) = self.source(handle) else {
            return XAUDIO2_E_INVALID_CALL;
        };
        let block_align = source.format.block_align as u32;
        if buffer.audio_bytes == 0
            || buffer.audio_bytes > MAX_BUFFER_BYTES
            || !buffer.audio_bytes.is_multiple_of(block_align)
            || buffer.audio_bytes as usize > buffer.audio_data.len()
        {
            return E_INVALIDARG;
        }
        if source.queue.len() >= MAX_QUEUED_BUFFERS {
            return XAUDIO2_E_INVALID_CALL;
        }
        let frames = buffer.audio_bytes / block_align;
        let play_length = if buffer.play_length == 0 {
            frames.saturating_sub(buffer.play_begin)
        } else {
            buffer.play_length
        };
        let play_end = buffer.play_begin as u64 + play_length as u64;
        if buffer.play_begin >= frames || play_length == 0 || play_end > frames as u64 {
            return E_INVALIDARG;
        }
        let (loop_begin, loop_end) = if buffer.loop_count == 0 {
            if buffer.loop_begin != 0 || buffer.loop_length != 0 {
                return E_INVALIDARG;
            }
            (0, 0)
        } else {
            let loop_length = if buffer.loop_length == 0 {
                play_end as u32 - buffer.loop_begin.min(play_end as u32)
            } else {
                buffer.loop_length
            };
            let loop_end = buffer.loop_begin as u64 + loop_length as u64;
            if buffer.loop_begin as u64 >= play_end
                || loop_end > frames as u64
                || loop_end <= buffer.play_begin as u64
                || buffer.loop_count > XAudio2Library::LOOP_INFINITE
            {
                return E_INVALIDARG;
            }
            (buffer.loop_begin, loop_end as u32)
        };
        let loops_left = buffer.loop_count;
        source.queue.push_back(QueuedBuffer {
            cursor: buffer.play_begin,
            play_end: play_end as u32,
            loop_begin,
            loop_end,
            loops_left,
            buffer,
        });
        0
    }

    pub fn flush_source_buffers(&mut self, handle: VoiceHandle) -> i32 {
        let Some(source) = self.source(handle) else {
            return XAUDIO2_E_INVALID_CALL;
        };
        if source.running {
            let playing = source
                .queue
                .front()
                .is_some_and(|front| front.cursor != front.buffer.play_begin);
            source.queue.truncate(if playing { 1 } else { 0 });
        } else {
            source.queue.clear();
            source.previous = [0.0; MAX_SOURCE_CHANNELS];
            source.current = [0.0; MAX_SOURCE_CHANNELS];
            source.fraction = 1.0;
        }
        0
    }

    pub fn state(&mut self, handle: VoiceHandle) -> VoiceState {
        match self.source(handle) {
            Some(source) => VoiceState {
                buffers_queued: source.queue.len() as u32,
                samples_played: source.samples_played,
            },
            None => VoiceState::default(),
        }
    }

    pub fn set_frequency_ratio(&mut self, handle: VoiceHandle, ratio: f32) -> i32 {
        let Some(source) = self.source(handle) else {
            return XAUDIO2_E_INVALID_CALL;
        };
        if !ratio.is_finite() {
            return E_INVALIDARG;
        }
        source.frequency_ratio = ratio.clamp(
            XAudio2Library::MIN_FREQUENCY_RATIO,
            source.max_frequency_ratio,
        );
        0
    }

    pub fn render(&mut self, output: &mut [f32]) {
        let channels = self.channels;
        let total = output.len() / channels;
        let mut done = 0;
        while done < total {
            let frames = (total - done).min(BLOCK_FRAMES);
            self.render_block(frames);
            output[done * channels..(done + frames) * channels]
                .copy_from_slice(&self.mix[..frames * channels]);
            done += frames;
        }
        #[cfg(feature = "testing")]
        if let Some(capture) = &mut self.capture {
            capture.extend_from_slice(&output[..total * channels]);
        }
    }

    fn render_block(&mut self, frames: usize) {
        let channels = self.channels;
        let rate = self.sample_rate;
        let mix = &mut self.mix[..frames * channels];
        mix.fill(0.0);
        for submix in self.submixes.iter_mut().flatten() {
            submix.input[..frames * submix.channels].fill(0.0);
        }
        let scratch = &mut self.scratch;
        let submixes = &mut self.submixes;
        for source in self.sources.iter_mut().flatten() {
            let source_channels = source.format.channels as usize;
            if !source.render(frames, rate, scratch) {
                continue;
            }
            let volume = source.volume;
            for send in &mut source.sends {
                match send.target {
                    VoiceHandle::Master => mix_into(
                        mix,
                        channels,
                        scratch,
                        source_channels,
                        frames,
                        send,
                        volume,
                    ),
                    VoiceHandle::Submix(index) => {
                        if let Some(Some(submix)) = submixes.get_mut(index) {
                            let submix_channels = submix.channels;
                            mix_into(
                                &mut submix.input,
                                submix_channels,
                                scratch,
                                source_channels,
                                frames,
                                send,
                                volume,
                            );
                        }
                    }
                    VoiceHandle::Source(_) => {}
                }
            }
        }
        for submix in self.submixes.iter_mut().flatten() {
            let submix_channels = submix.channels;
            let input = &mut submix.input[..frames * submix_channels];
            if let Some(effect) = &mut submix.effect {
                effect.process(input);
            }
            let volume = submix.volume;
            for send in &mut submix.sends {
                if send.target == VoiceHandle::Master {
                    mix_into(mix, channels, input, submix_channels, frames, send, volume);
                }
            }
        }
        let start = self.applied_master_volume;
        let target = self.master_volume;
        self.applied_master_volume = target;
        let delta = (target - start) / frames as f32;
        for frame in 0..frames {
            let gain = start + delta * (frame + 1) as f32;
            for channel in 0..channels {
                let sample = &mut mix[frame * channels + channel];
                *sample = (*sample * gain).clamp(-1.0, 1.0);
            }
        }
    }

    #[cfg(feature = "testing")]
    pub fn set_capture(&mut self, capture: bool) {
        self.capture = if capture { Some(Vec::new()) } else { None };
    }

    #[cfg(feature = "testing")]
    pub fn take_capture(&mut self) -> Vec<f32> {
        self.capture
            .as_mut()
            .map(std::mem::take)
            .unwrap_or_default()
    }
}
