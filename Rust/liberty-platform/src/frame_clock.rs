use std::cell::Cell;
use std::sync::LazyLock;

use crate::Settings;
use crate::clock;

static FIXED_FRAME_SECONDS: LazyLock<f64> = LazyLock::new(|| {
    let rate = Settings::number("Game", "FixedFrameRate", 0.0);
    if rate > 0.0 { 1.0 / rate } else { 0.0 }
});

thread_local! {
    static FRAME_START: Cell<f64> = Cell::new(clock::timestamp());
}

pub struct FrameClock;

impl FrameClock {
    pub fn fixed_frame_seconds() -> f64 {
        *FIXED_FRAME_SECONDS
    }

    pub fn frame_start() -> f64 {
        FRAME_START.get()
    }

    pub fn wait_frame(minimum_seconds: f64) -> f64 {
        if Self::fixed_frame_seconds() > 0.0 {
            return Self::fixed_frame_seconds();
        }
        loop {
            let remaining = minimum_seconds - clock::elapsed_seconds(FRAME_START.get());
            if remaining <= 0.0 {
                break;
            }
            if !timer::wait(remaining) {
                break;
            }
        }
        let now = clock::timestamp();
        let length = now - FRAME_START.get();
        FRAME_START.set(now);
        length
    }
}

#[cfg(windows)]
mod timer {
    use std::ffi::c_void;

    use windows_sys::Win32::System::Threading::{
        CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, CreateWaitableTimerExW, INFINITE, SetWaitableTimer,
        TIMER_ALL_ACCESS, WaitForSingleObject,
    };

    struct Timer(*mut c_void);

    thread_local! {
        static TIMER: Timer = Timer(unsafe {
            CreateWaitableTimerExW(std::ptr::null(), std::ptr::null(), CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS)
        });
    }

    pub fn wait(seconds: f64) -> bool {
        TIMER.with(|timer| {
            if timer.0.is_null() {
                std::thread::sleep(std::time::Duration::from_millis(1));
                return true;
            }
            let relative_due_time_in_100_nanoseconds: i64 =
                -((seconds * 10_000_000.0) as i64).max(1);
            unsafe {
                if SetWaitableTimer(
                    timer.0,
                    &relative_due_time_in_100_nanoseconds,
                    0,
                    None,
                    std::ptr::null(),
                    0,
                ) == 0
                {
                    std::thread::sleep(std::time::Duration::from_millis(1));
                    return true;
                }
                WaitForSingleObject(timer.0, INFINITE);
            }
            true
        })
    }
}

#[cfg(all(not(windows), not(target_arch = "wasm32")))]
mod timer {
    pub fn wait(seconds: f64) -> bool {
        std::thread::sleep(std::time::Duration::from_secs_f64(seconds.max(1e-7)));
        true
    }
}

#[cfg(target_arch = "wasm32")]
mod timer {
    pub fn wait(_seconds: f64) -> bool {
        false
    }
}
