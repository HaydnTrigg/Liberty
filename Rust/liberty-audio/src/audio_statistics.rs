use std::sync::atomic::{AtomicBool, AtomicI32, Ordering};

static ENGINE_RUNNING: AtomicBool = AtomicBool::new(false);
static ARCHETYPES: AtomicI32 = AtomicI32::new(0);
static ARCHETYPE_FAILURES: AtomicI32 = AtomicI32::new(0);
static DECODE_FAILURES: AtomicI32 = AtomicI32::new(0);
static VOICE_FAILURES: AtomicI32 = AtomicI32::new(0);
static STREAMS_OPENED: AtomicI32 = AtomicI32::new(0);
static STREAM_FAILURES: AtomicI32 = AtomicI32::new(0);

pub struct AudioStatistics;

impl AudioStatistics {
    pub fn engine_running() -> bool {
        ENGINE_RUNNING.load(Ordering::Relaxed)
    }

    pub(crate) fn set_engine_running(running: bool) {
        ENGINE_RUNNING.store(running, Ordering::Relaxed);
    }

    pub fn archetypes() -> i32 {
        ARCHETYPES.load(Ordering::Relaxed)
    }

    pub(crate) fn add_archetype() {
        ARCHETYPES.fetch_add(1, Ordering::Relaxed);
    }

    pub fn archetype_failures() -> i32 {
        ARCHETYPE_FAILURES.load(Ordering::Relaxed)
    }

    pub(crate) fn add_archetype_failure() {
        ARCHETYPE_FAILURES.fetch_add(1, Ordering::Relaxed);
    }

    pub fn decode_failures() -> i32 {
        DECODE_FAILURES.load(Ordering::Relaxed)
    }

    pub(crate) fn add_decode_failure() {
        DECODE_FAILURES.fetch_add(1, Ordering::Relaxed);
    }

    pub fn voice_failures() -> i32 {
        VOICE_FAILURES.load(Ordering::Relaxed)
    }

    pub(crate) fn add_voice_failure() {
        VOICE_FAILURES.fetch_add(1, Ordering::Relaxed);
    }

    pub fn streams_opened() -> i32 {
        STREAMS_OPENED.load(Ordering::Relaxed)
    }

    pub(crate) fn add_stream_opened() {
        STREAMS_OPENED.fetch_add(1, Ordering::Relaxed);
    }

    pub fn stream_failures() -> i32 {
        STREAM_FAILURES.load(Ordering::Relaxed)
    }

    pub(crate) fn add_stream_failure() {
        STREAM_FAILURES.fetch_add(1, Ordering::Relaxed);
    }
}
