use crate::common::Timing;
use std::cell::Cell;

thread_local! {
    static SERVER_CLOCK: Cell<ServerClock> = const { Cell::new(ServerClock::NONE) };
}

#[derive(Clone, Copy)]
pub struct ServerClock {
    offset: f64,
    jitter: f64,
    batch_time: f64,
    received_at: f64,
    synchronized: bool,
    delay: f64,
    delayed_at: f64,
}

impl ServerClock {
    const NONE: ServerClock = ServerClock {
        offset: 0.0,
        jitter: 0.0,
        batch_time: 0.0,
        received_at: 0.0,
        synchronized: false,
        delay: 0.0,
        delayed_at: 0.0,
    };
    pub const TICK: f64 = 1.0 / 60.0;
    const RESYNCHRONIZE_ERROR: f64 = 1.0;
    const SETTLE_TIME: f64 = 2.0;
    const JITTER_WEIGHT: f64 = 0.1;
    const DELAY_TICKS: f64 = 2.0;
    const DELAY_SLEW: f64 = 0.05;

    pub fn receive(server_time: f64) {
        let local = Timing::get_global_time();
        SERVER_CLOCK.with(|cell| {
            let mut clock = cell.get();
            let sample = server_time - local;
            if !clock.synchronized || (sample - clock.offset).abs() > Self::RESYNCHRONIZE_ERROR {
                clock.offset = sample;
                clock.jitter = 0.0;
                clock.synchronized = true;
                clock.delay = Self::target_delay(&clock);
                clock.delayed_at = local;
            } else if sample > clock.offset {
                clock.offset = sample;
            } else {
                let settle = ((local - clock.received_at) / Self::SETTLE_TIME).clamp(0.0, 1.0);
                clock.offset += (sample - clock.offset) * settle;
            }
            clock.jitter += (clock.offset - sample - clock.jitter) * Self::JITTER_WEIGHT;
            clock.batch_time = server_time;
            clock.received_at = local;
            cell.set(clock);
        });
    }

    fn target_delay(clock: &ServerClock) -> f64 {
        Self::DELAY_TICKS * Self::TICK + clock.jitter - clock.offset
    }

    pub fn render_time() -> f64 {
        let local = Timing::get_global_time();
        SERVER_CLOCK.with(|cell| {
            let mut clock = cell.get();
            let slew = (local - clock.delayed_at).abs() * Self::DELAY_SLEW;
            clock.delay += (Self::target_delay(&clock) - clock.delay).clamp(-slew, slew);
            clock.delayed_at = local;
            cell.set(clock);
            local - clock.delay
        })
    }

    pub fn server_now() -> f64 {
        Timing::get_global_time() + SERVER_CLOCK.with(Cell::get).offset
    }

    pub fn batch_time() -> f64 {
        SERVER_CLOCK.with(Cell::get).batch_time
    }
}
