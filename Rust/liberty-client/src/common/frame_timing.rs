use crate::common::PerformanceMetrics;
use crate::common::Sound;
use liberty_game::server::Pause;
use liberty_game::server::SessionSettings;
use liberty_platform::FloatConversion;
use liberty_platform::FrameClock;
use liberty_platform::Settings;
use std::cell::Cell;

thread_local! {
    static FRAME_TIMING_FRAME_RATE_CAP: Cell<f32> = const { Cell::new(200.0) };
    static FRAME_TIMING_TOTAL_TIME: Cell<f64> = Cell::new(Default::default());
    static FRAME_TIMING_CLAMPED_DELTA: Cell<f64> = Cell::new(Default::default());
    static FRAME_TIMING_REAL_DELTA: Cell<f64> = Cell::new(Default::default());
    static FRAME_TIMING_FRAME_COUNT: Cell<i32> = Cell::new(Default::default());
    static FRAME_TIMING_PAUSE_COUNT: Cell<i32> = Cell::new(Default::default());
    static FRAME_TIMING_SUSPEND_COUNT: Cell<i32> = Cell::new(Default::default());
    static FRAME_TIMING_RENDER_EVERY: Cell<i32> = Cell::new(1.max(FloatConversion::double_to_int(Settings::number("Graphics", "DrawEvery", 1.0))));
    static FRAME_TIMING_RENDERING: Cell<bool> = Cell::new(Default::default());
    static FRAME_TIMING_SKIPPED_TIME: Cell<f64> = Cell::new(Default::default());
    static FRAME_TIMING_RENDER_DELTA: Cell<f64> = Cell::new(Default::default());
}

pub struct FrameTiming;

impl FrameTiming {
    pub fn frame_rate_cap() -> f32 {
        FRAME_TIMING_FRAME_RATE_CAP.with(Cell::get)
    }
    pub fn set_frame_rate_cap(value: f32) {
        FRAME_TIMING_FRAME_RATE_CAP.with(|cell| cell.set(value));
    }
    pub const SLOWEST_FRAME_RATE: f64 = 1.0;
    pub fn clamped_delta() -> f64 {
        FRAME_TIMING_CLAMPED_DELTA.with(Cell::get)
    }
    pub fn set_clamped_delta(value: f64) {
        FRAME_TIMING_CLAMPED_DELTA.with(|cell| cell.set(value));
    }
    pub fn real_delta() -> f64 {
        FRAME_TIMING_REAL_DELTA.with(Cell::get)
    }
    pub fn pause_count() -> i32 {
        FRAME_TIMING_PAUSE_COUNT.with(Cell::get)
    }
    pub fn set_pause_count(value: i32) {
        FRAME_TIMING_PAUSE_COUNT.with(|cell| cell.set(value));
    }
    pub fn suspend_count() -> i32 {
        FRAME_TIMING_SUSPEND_COUNT.with(Cell::get)
    }
    pub fn set_suspend_count(value: i32) {
        FRAME_TIMING_SUSPEND_COUNT.with(|cell| cell.set(value));
    }
    pub fn render_every() -> i32 {
        FRAME_TIMING_RENDER_EVERY.with(Cell::get)
    }
    fn rendering() -> bool {
        FRAME_TIMING_RENDERING.with(Cell::get)
    }
    fn set_rendering(value: bool) {
        FRAME_TIMING_RENDERING.with(|cell| cell.set(value));
    }
    fn skipped_time() -> f64 {
        FRAME_TIMING_SKIPPED_TIME.with(Cell::get)
    }
    fn set_skipped_time(value: f64) {
        FRAME_TIMING_SKIPPED_TIME.with(|cell| cell.set(value));
    }
    fn render_delta() -> f64 {
        FRAME_TIMING_RENDER_DELTA.with(Cell::get)
    }
    fn set_render_delta(value: f64) {
        FRAME_TIMING_RENDER_DELTA.with(|cell| cell.set(value));
    }
    pub fn get_delta() -> f64 {
        if Self::pause_count() != 0 {
            return 0.0;
        }

        if Self::rendering() {
            Self::render_delta()
        } else {
            Self::clamped_delta()
        }
    }
    pub fn begin_render() -> bool {
        if Self::frame_count() % Self::render_every() != 0 {
            return false;
        }

        if !Self::rendering() {
            Self::set_render_delta(Self::skipped_time() + Self::clamped_delta());
            Self::set_rendering(true);
        }

        true
    }
    pub fn pause() {
        Self::set_pause_count(Self::pause_count().wrapping_add(1));
    }
    pub fn unpause() {
        Self::set_pause_count(Self::pause_count().wrapping_sub(1));
    }
    pub fn suspend(suspend: bool) {
        if suspend {
            if Self::suspend_count() == 0 && SessionSettings::current().pause == Pause::Solo {
                Sound::pause_all();
            }

            Self::set_suspend_count(Self::suspend_count().wrapping_add(1));
        } else {
            Self::set_suspend_count(Self::suspend_count().wrapping_sub(1));
            if Self::suspend_count() == 0 && SessionSettings::current().pause == Pause::Solo {
                Sound::resume_all();
            }
        }
    }
    pub fn is_suspended() -> bool {
        Self::suspend_count() > 0
    }
    pub fn is_game_suspended() -> bool {
        if SessionSettings::current().pause == Pause::Solo {
            return Self::suspend_count() > 0;
        }

        false
    }
    pub fn update() {
        Self::set_skipped_time(if Self::frame_count() % Self::render_every() != 0 {
            Self::skipped_time() + Self::get_delta()
        } else {
            0.0
        });
        Self::set_rendering(false);

        let mut seconds = FrameClock::wait_frame(1.0 / f64::from(Self::frame_rate_cap()));
        FRAME_TIMING_REAL_DELTA.with(|cell| cell.set(seconds));

        if seconds >= 1.0 / Self::SLOWEST_FRAME_RATE {
            seconds = 1.0 / Self::SLOWEST_FRAME_RATE;
        }

        Self::set_clamped_delta(seconds);
        PerformanceMetrics::record_frame(seconds);

        Self::set_total_time(Self::total_time() + seconds);
        Self::set_frame_count(Self::frame_count().wrapping_add(1));
    }
    pub fn hold() {
        Self::set_total_time(Self::total_time() - Self::clamped_delta());
    }
    pub fn total_time() -> f64 {
        FRAME_TIMING_TOTAL_TIME.with(Cell::get)
    }
    pub fn set_total_time(value: f64) {
        FRAME_TIMING_TOTAL_TIME.with(|cell| cell.set(value));
    }
    pub fn frame_count() -> i32 {
        FRAME_TIMING_FRAME_COUNT.with(Cell::get)
    }
    pub fn set_frame_count(value: i32) {
        FRAME_TIMING_FRAME_COUNT.with(|cell| cell.set(value));
    }
}
