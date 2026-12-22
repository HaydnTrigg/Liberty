use std::sync::{Arc, Mutex, MutexGuard};

use liberty_platform::{Log, LogSeverity};

use crate::decoding::StreamDecoder;
use crate::{AudioEngine, AudioStatistics, StreamStatus, Streamer, Voice};

const BUFFER_COUNT: usize = 3;

pub type AudioStreamRef = Arc<AudioStream>;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
enum State {
    Open,
    Starting,
    Playing,
    Draining,
    Completed,
    Stopped,
    Closed,
}

struct AudioStreamInner {
    decoder: StreamDecoder,
    voice: Voice,
    looping: bool,
    buffers: [Vec<u8>; BUFFER_COUNT],
    ring_head: usize,
    state: State,
    decoder_ended: bool,
}

pub struct AudioStream {
    name: String,
    inner: Mutex<AudioStreamInner>,
}

impl AudioStream {
    fn new(
        decoder: StreamDecoder,
        voice: Voice,
        looping: bool,
        buffer_bytes: i32,
        name: &str,
        play: bool,
    ) -> AudioStream {
        let mut inner = AudioStreamInner {
            decoder,
            voice,
            looping,
            buffers: std::array::from_fn(|_| vec![0; buffer_bytes as usize]),
            ring_head: 0,
            state: if play { State::Starting } else { State::Open },
            decoder_ended: false,
        };
        inner.voice.set_pan(0.0);
        AudioStream {
            name: name.to_string(),
            inner: Mutex::new(inner),
        }
    }

    fn inner(&self) -> MutexGuard<'_, AudioStreamInner> {
        self.inner
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
    }

    pub fn status(&self) -> StreamStatus {
        let _sync = Streamer::sync();
        match self.inner().state {
            State::Playing | State::Draining => StreamStatus::Playing,
            State::Completed => StreamStatus::Completed,
            State::Closed => StreamStatus::Invalid,
            _ => StreamStatus::Stopped,
        }
    }

    pub(crate) fn open(
        engine: &Arc<AudioEngine>,
        file: Vec<u8>,
        play: bool,
        looping: bool,
        buffer_seconds: f32,
        name: &str,
    ) -> Option<AudioStream> {
        if buffer_seconds <= 0.0 {
            return None;
        }
        let decoder = StreamDecoder::open(Arc::from(file), name)?;
        let Some(voice) = engine.create_voice(
            decoder.channels(),
            decoder.samples_per_second(),
            decoder.bits_per_sample(),
        ) else {
            Log::error(&format!(
                "StreamingSound: '{name}': failed to create a voice"
            ));
            AudioStatistics::add_voice_failure();
            return None;
        };

        let frame_bytes = decoder.frame_bytes();
        let mut buffer_bytes =
            (decoder.samples_per_second() as f64 * frame_bytes as f64 * buffer_seconds as f64
                / BUFFER_COUNT as f64) as i32;
        buffer_bytes -= buffer_bytes % frame_bytes;
        if buffer_bytes == 0 {
            buffer_bytes = frame_bytes;
        }
        Some(AudioStream::new(
            decoder,
            voice,
            looping,
            buffer_bytes,
            name,
            play,
        ))
    }

    pub fn stop(&self) {
        let _sync = Streamer::sync();
        let mut inner = self.inner();
        match inner.state {
            State::Starting => inner.state = State::Stopped,
            State::Playing | State::Draining => {
                inner.voice.stop();
                inner.state = State::Stopped;
            }
            _ => {}
        }
    }

    pub fn restart(&self) {
        let _sync = Streamer::sync();
        let mut inner = self.inner();
        match inner.state {
            State::Completed => {
                inner.rewind();
                inner.play();
            }
            State::Open | State::Starting | State::Stopped => inner.play(),
            _ => {}
        }
    }

    pub fn set_volume(&self, decibels: f32) {
        let _sync = Streamer::sync();
        let mut inner = self.inner();
        if inner.state != State::Closed {
            inner.voice.set_volume(decibels);
        }
    }

    pub fn set_pan(&self, decibels: f32) {
        let _sync = Streamer::sync();
        let mut inner = self.inner();
        if inner.state != State::Closed {
            inner.voice.set_pan(decibels);
        }
    }

    pub fn dispose(&self) {
        let mut sync = Streamer::sync();
        let mut inner = self.inner();
        if inner.state != State::Closed {
            Streamer::remove(&mut sync, self);
            inner.close();
        }
    }

    pub(crate) fn close(&self) {
        self.inner().close();
    }

    pub(crate) fn update(&self) {
        let mut inner = self.inner();
        match inner.state {
            State::Starting => inner.play(),
            State::Playing => {
                if inner.voice.buffers_queued() == 0 {
                    Log::once(
                        LogSeverity::Warning,
                        &format!("StreamingSound underrun {}", self.name),
                        &format!("StreamingSound: '{}' ran out of queued audio", self.name),
                    );
                }
                inner.pump();
            }
            State::Draining if inner.voice.buffers_queued() == 0 => {
                inner.voice.stop();
                inner.state = State::Completed;
            }
            _ => {}
        }
    }
}

impl AudioStreamInner {
    fn close(&mut self) {
        self.state = State::Closed;
        self.voice.dispose();
    }

    fn play(&mut self) {
        self.state = if self.decoder_ended {
            State::Draining
        } else {
            State::Playing
        };
        self.pump();
        self.voice.start();
    }

    fn rewind(&mut self) {
        self.voice.stop();
        self.voice.flush();
        self.decoder.seek_to_start();
        self.decoder_ended = false;
        self.ring_head = 0;
    }

    fn pump(&mut self) {
        if self.state != State::Playing {
            return;
        }
        let mut queued = self.voice.buffers_queued();
        while queued < BUFFER_COUNT as i32 {
            let mut buffer = std::mem::take(&mut self.buffers[self.ring_head]);
            let filled = self.fill(&mut buffer);
            let submitted: Option<Arc<[u8]>> = if filled > 0 {
                Some(Arc::from(&buffer[..filled as usize]))
            } else {
                None
            };
            self.buffers[self.ring_head] = buffer;
            if let Some(samples) = submitted {
                if !self
                    .voice
                    .submit(&samples, filled, self.decoder_ended, 0, 0, 0)
                {
                    break;
                }
                self.ring_head = (self.ring_head + 1) % BUFFER_COUNT;
                queued += 1;
            }
            if self.decoder_ended {
                self.state = State::Draining;
                break;
            }
            if filled == 0 {
                break;
            }
        }
    }

    fn fill(&mut self, buffer: &mut [u8]) -> i32 {
        let length = buffer.len() as i32;
        let mut total = 0;
        while total < length {
            let bytes_read = self.decoder.read(&mut buffer[total as usize..]);
            total += bytes_read;
            if !self.decoder.ended() {
                if bytes_read == 0 {
                    break;
                }
                continue;
            }
            if !self.looping || (bytes_read == 0 && total == 0) {
                self.decoder_ended = true;
                break;
            }
            self.decoder.seek_to_start();
        }
        total
    }
}
