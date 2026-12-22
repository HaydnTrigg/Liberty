use std::collections::VecDeque;
use std::sync::{Arc, Mutex, MutexGuard};
use std::time::Duration;

use liberty_platform::{Log, LogSeverity};

use crate::{AudioEngine, SourcePcm, Voice};

const BUFFER_BYTES: usize = 16384;

const MAX_QUEUED_BUFFERS: usize = 64;

struct PcmStreamInner {
    voice: Voice,
    free: Vec<Vec<u8>>,
    queued: VecDeque<Vec<u8>>,
    frames_written: i64,
    played_at_start: u64,
    started: bool,
    disposed: bool,
}

pub struct PcmStream {
    sync: Mutex<PcmStreamInner>,
    frame_bytes: i32,
    rate: i32,
}

impl PcmStream {
    pub fn new(channels: i32, rate: i32) -> Result<PcmStream, String> {
        if !(1..=SourcePcm::MAX_CHANNELS).contains(&channels) {
            panic!("1 or 2 channels (Parameter 'channels')\nActual value was {channels}.");
        }
        let engine =
            AudioEngine::current().ok_or_else(|| "There is no audio engine".to_string())?;
        let voice = engine
            .create_voice(channels, rate, SourcePcm::SAMPLE_BITS)
            .ok_or_else(|| format!("No voice for {channels} channels at {rate} Hz"))?;
        Ok(PcmStream {
            sync: Mutex::new(PcmStreamInner {
                voice,
                free: Vec::new(),
                queued: VecDeque::new(),
                frames_written: 0,
                played_at_start: 0,
                started: false,
                disposed: false,
            }),
            frame_bytes: channels * size_of::<i16>() as i32,
            rate,
        })
    }

    fn lock(&self) -> MutexGuard<'_, PcmStreamInner> {
        self.sync
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
    }

    pub fn queued(&self) -> Duration {
        let inner = self.lock();
        if inner.disposed {
            return Duration::ZERO;
        }
        let frames = inner.frames_written - inner.voice.samples_played() as i64;
        Duration::from_secs_f64(frames.max(0) as f64 / self.rate as f64)
    }

    pub fn played(&self) -> i64 {
        let inner = self.lock();
        if !inner.started || inner.disposed {
            return 0;
        }
        inner
            .voice
            .samples_played()
            .wrapping_sub(inner.played_at_start) as i64
    }

    pub fn played_time(&self) -> Duration {
        Duration::from_secs_f64((self.played() as f64 / self.rate as f64).max(0.0))
    }

    pub fn write(&self, bytes: &[u8]) {
        let mut bytes = &bytes[..bytes.len() - bytes.len() % self.frame_bytes as usize];
        let mut inner = self.lock();
        if inner.disposed {
            return;
        }
        inner.reclaim();
        while !bytes.is_empty() {
            if inner.queued.len() >= MAX_QUEUED_BUFFERS {
                Log::once(
                    LogSeverity::Warning,
                    "PcmStream full",
                    &format!("PcmStream: {MAX_QUEUED_BUFFERS} buffers queued, samples dropped"),
                );
                return;
            }
            let mut buffer = inner.free.pop().unwrap_or_else(|| vec![0; BUFFER_BYTES]);
            let count = bytes.len().min(BUFFER_BYTES);
            buffer[..count].copy_from_slice(&bytes[..count]);
            let samples: Arc<[u8]> = Arc::from(&buffer[..count]);
            if !inner.voice.submit(&samples, count as i32, false, 0, 0, 0) {
                inner.free.push(buffer);
                return;
            }
            inner.queued.push_back(buffer);
            inner.frames_written += (count / self.frame_bytes as usize) as i64;
            bytes = &bytes[count..];
        }
    }

    pub fn start(&self) {
        let mut inner = self.lock();
        if inner.started || inner.disposed {
            return;
        }
        inner.played_at_start = inner.voice.samples_played();
        inner.voice.start();
        inner.started = true;
    }

    pub fn dispose(&self) {
        let mut inner = self.lock();
        if inner.disposed {
            return;
        }
        inner.disposed = true;
        inner.voice.dispose();
        inner.queued.clear();
        inner.free.clear();
    }
}

impl PcmStreamInner {
    fn reclaim(&mut self) {
        let still_queued = self.voice.buffers_queued() as usize;
        while self.queued.len() > still_queued {
            if let Some(buffer) = self.queued.pop_front() {
                self.free.push(buffer);
            }
        }
    }
}
