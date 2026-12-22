use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex, MutexGuard};

use liberty_platform::Log;

use crate::{AudioEngine, AudioStatistics, AudioStream, AudioStreamRef};

const DEFAULT_BUFFER_SECONDS: f32 = 1.0;

const UPDATE_INTERVAL_MILLISECONDS: u64 = 40;
#[cfg(not(target_arch = "wasm32"))]
const SHUTDOWN_WAIT_MILLISECONDS: u64 = 2000;

pub(crate) struct StreamerState {
    streams: Vec<AudioStreamRef>,
    engine: Option<Arc<AudioEngine>>,
    #[cfg(not(target_arch = "wasm32"))]
    thread: Option<std::thread::JoinHandle<()>>,
    #[cfg(target_arch = "wasm32")]
    thread: Option<f64>,
    buffer_seconds: f32,
}

static SYNC: Mutex<StreamerState> = Mutex::new(StreamerState {
    streams: Vec::new(),
    engine: None,
    thread: None,
    buffer_seconds: 0.0,
});
static STOP_REQUESTED: AtomicBool = AtomicBool::new(false);

pub struct Streamer;

impl Streamer {
    pub(crate) fn sync() -> MutexGuard<'static, StreamerState> {
        SYNC.lock().unwrap_or_else(|poisoned| poisoned.into_inner())
    }

    pub fn initialize(seconds: f32) -> bool {
        let mut sync = Streamer::sync();
        sync.buffer_seconds = if seconds != 0.0 {
            seconds
        } else {
            DEFAULT_BUFFER_SECONDS
        };
        if sync.thread.is_some() {
            return true;
        }
        sync.engine = AudioEngine::current();
        if sync.engine.is_none() {
            Log::error("SoundStreamer: there is no audio engine.");
            return false;
        }
        STOP_REQUESTED.store(false, Ordering::SeqCst);
        #[cfg(not(target_arch = "wasm32"))]
        {
            match std::thread::Builder::new()
                .name("Liberty.Audio streamer".into())
                .spawn(Streamer::run)
            {
                Ok(thread) => sync.thread = Some(thread),
                Err(error) => panic!("{error}"),
            }
        }
        #[cfg(target_arch = "wasm32")]
        {
            sync.thread = Some(liberty_platform::clock::timestamp());
        }
        true
    }

    pub fn shutdown() {
        let running = {
            let mut sync = Streamer::sync();
            STOP_REQUESTED.store(true, Ordering::SeqCst);
            sync.thread.take()
        };
        #[cfg(not(target_arch = "wasm32"))]
        if let Some(thread) = running {
            let waited = std::time::Instant::now();
            while !thread.is_finished()
                && waited.elapsed() < std::time::Duration::from_millis(SHUTDOWN_WAIT_MILLISECONDS)
            {
                std::thread::sleep(std::time::Duration::from_millis(1));
            }
            if thread.is_finished() {
                let _ = thread.join();
            }
        }
        #[cfg(target_arch = "wasm32")]
        let _ = running;
        let mut sync = Streamer::sync();
        for stream in &sync.streams {
            stream.close();
        }
        sync.streams.clear();
        sync.engine = None;
    }

    pub fn open(file: Vec<u8>, play: bool, looping: bool, name: &str) -> Option<AudioStreamRef> {
        let mut sync = Streamer::sync();
        let stream = match (&sync.thread, &sync.engine) {
            (Some(_), Some(engine)) => {
                AudioStream::open(engine, file, play, looping, sync.buffer_seconds, name)
            }
            _ => None,
        };
        let Some(stream) = stream else {
            AudioStatistics::add_stream_failure();
            return None;
        };
        let stream = Arc::new(stream);
        sync.streams.push(stream.clone());
        AudioStatistics::add_stream_opened();
        Some(stream)
    }

    pub(crate) fn remove(sync: &mut StreamerState, stream: &AudioStream) {
        if let Some(index) = sync
            .streams
            .iter()
            .position(|listed| std::ptr::eq(Arc::as_ptr(listed), stream))
        {
            sync.streams.remove(index);
        }
    }

    fn update_all(sync: &StreamerState) {
        for stream in &sync.streams {
            stream.update();
        }
    }

    #[cfg(not(target_arch = "wasm32"))]
    fn run() {
        while !STOP_REQUESTED.load(Ordering::SeqCst) {
            {
                let sync = Streamer::sync();
                Streamer::update_all(&sync);
            }
            std::thread::sleep(std::time::Duration::from_millis(
                UPDATE_INTERVAL_MILLISECONDS,
            ));
        }
    }

    #[cfg(target_arch = "wasm32")]
    pub(crate) fn pump() {
        let mut sync = Streamer::sync();
        let Some(last) = sync.thread else {
            return;
        };
        let now = liberty_platform::clock::timestamp();
        if STOP_REQUESTED.load(Ordering::SeqCst)
            || (now - last) * 1000.0 < UPDATE_INTERVAL_MILLISECONDS as f64
        {
            return;
        }
        sync.thread = Some(now);
        Streamer::update_all(&sync);
    }
}
