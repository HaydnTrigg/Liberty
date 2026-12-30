use crate::common::PerSide;
use crate::common::PlayerAccount;
use crate::common::Side;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::Settings;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static TIMING_TICKS_PER_SECOND: Cell<f64> = const { Cell::new(0.0) };
    static TIMING_SECONDS_PER_TICK: Cell<f64> = const { Cell::new(0.0) };
    static TIMING_GLOBAL_TIME: PerSide<Cell<f64>> = Default::default();
    static TIMING_MACHINE_SPEED_MEGAHERTZ: Cell<i32> = const { Cell::new(-1) };
}

pub struct Timing;

impl Timing {
    pub fn ticks_per_second() -> f64 {
        TIMING_TICKS_PER_SECOND.with(Cell::get)
    }
    pub fn set_ticks_per_second(value: f64) {
        TIMING_TICKS_PER_SECOND.with(|cell| cell.set(value));
    }
    pub fn seconds_per_tick() -> f64 {
        TIMING_SECONDS_PER_TICK.with(Cell::get)
    }
    pub fn set_seconds_per_tick(value: f64) {
        TIMING_SECONDS_PER_TICK.with(|cell| cell.set(value));
    }
    pub fn global_time() -> f64 {
        TIMING_GLOBAL_TIME.with(|sides| Side::pick(sides).get())
    }
    pub fn set_global_time(value: f64) {
        TIMING_GLOBAL_TIME.with(|sides| Side::pick(sides).set(value));
    }
    pub fn machine_speed_megahertz() -> i32 {
        TIMING_MACHINE_SPEED_MEGAHERTZ.with(Cell::get)
    }
    pub fn set_machine_speed_megahertz(value: i32) {
        TIMING_MACHINE_SPEED_MEGAHERTZ.with(|cell| cell.set(value));
    }
    pub const HERTZ_PER_MEGAHERTZ: f64 = 1000000.0;
    const FALLBACK_MEGAHERTZ: f64 = if cfg!(windows) { 750.0 } else { 2000.0 };
    const COUNTER_FREQUENCY: f64 = 1000000000.0;
    fn tick_count_64() -> i64 {
        (liberty_platform::clock::timestamp() * 1000.0) as i64
    }
    pub fn get_machine_speed() -> i32 {
        if Timing::machine_speed_megahertz() < 0 {
            Timing::set_machine_speed_megahertz(FloatConversion::double_to_int(
                FloatConversion::double_to_int(
                    Timing::test_clock_speed() / Timing::HERTZ_PER_MEGAHERTZ * 10.0,
                ) as f64
                    * 0.1,
            ));
        }
        Timing::machine_speed_megahertz()
    }
    pub fn update_global_time(delta: f64) {
        Timing::set_global_time(Timing::global_time() + delta);
    }
    pub fn get_global_time() -> f64 {
        Timing::global_time()
    }
    pub fn initialize() {
        if Timing::ticks_per_second() == 0.0 {
            Timing::set_ticks_per_second(Timing::query_frequency());
            Timing::set_seconds_per_tick(1.0 / Timing::ticks_per_second());
        }
    }
    pub fn read_ticks() -> i64 {
        Timing::initialize();
        Timing::query_counter()
    }
    pub fn seconds(ticks: i64) -> f64 {
        ticks as f64 * Timing::seconds_per_tick()
    }
    pub fn read() -> f64 {
        Timing::read_ticks() as f64 * Timing::seconds_per_tick()
    }
    pub fn query_counter() -> i64 {
        (liberty_platform::clock::timestamp() * Timing::COUNTER_FREQUENCY) as i64
    }
    pub fn query_frequency() -> f64 {
        Timing::COUNTER_FREQUENCY
    }
    pub fn test_clock_speed() -> f64 {
        let configured = Settings::number("Game", "MachineSpeedMHz", 0.0);
        if configured > 0.0 {
            return configured * Timing::HERTZ_PER_MEGAHERTZ;
        }
        if let Some(megahertz) = PlayerAccount::machine_registry_value(
            "HARDWARE\\DESCRIPTION\\System\\CentralProcessor\\0",
            "~MHz",
        )
        .filter(|value| value.len() == 4)
        .map(|value| i32::from_le_bytes([value[0], value[1], value[2], value[3]]))
        .filter(|&megahertz| megahertz > 0)
        {
            return megahertz as f64 * Timing::HERTZ_PER_MEGAHERTZ;
        }
        if cfg!(windows) {
            Log::warning("TestClockSpeed - failed!");
        }
        Timing::HERTZ_PER_MEGAHERTZ * Timing::FALLBACK_MEGAHERTZ
    }
}

#[derive(Default)]
pub struct TimingDelta {
    pub this: Weak<Self>,
    pub delta_time: Cell<f64>,
    pub start_ticks: Cell<i64>,
    pub stop_ticks: Cell<i64>,
    pub start_time: Cell<i64>,
    pub stop_time: Cell<i64>,
    pub started: Cell<bool>,
    pub stopped: Cell<bool>,
}

impl TimingDelta {
    const CLOCK_DISAGREEMENT_LIMIT: i32 = 50;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            delta_time: Cell::new(Default::default()),
            start_ticks: Cell::new(Default::default()),
            stop_ticks: Cell::new(Default::default()),
            start_time: Cell::new(Default::default()),
            stop_time: Cell::new(Default::default()),
            started: Cell::new(Default::default()),
            stopped: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn ensure_started(&self) {
        if !self.started.get() {
            self.start();
        }
    }
    pub fn start(&self) {
        self.start_ticks.set(Timing::read_ticks());
        self.start_time.set(Timing::tick_count_64());
        self.started.set(true);
        self.stopped.set(false);
    }
    pub fn stop(&self) {
        self.ensure_started();
        self.stop_ticks.set(Timing::read_ticks());
        self.stop_time.set(Timing::tick_count_64());
        self.stopped.set(true);
    }
    pub fn swap(&self) {
        if self.stopped.get() {
            self.start_ticks.set(self.stop_ticks.get());
            self.start_time.set(self.stop_time.get());
            self.started.set(true);
            self.stopped.set(false);
        }
    }
    pub fn compute_delta_time(&self) {
        if !self.started.get() || !self.stopped.get() {
            self.delta_time.set(0.0);
            return;
        }
        self.delta_time.set(Timing::seconds(
            self.stop_ticks.get().wrapping_sub(self.start_ticks.get()),
        ));
        let elapsed = self.stop_time.get().wrapping_sub(self.start_time.get());
        if (FloatConversion::double_to_int(self.delta_time.get() * 1000.0) as i64)
            .wrapping_sub(elapsed)
            .wrapping_abs()
            > TimingDelta::CLOCK_DISAGREEMENT_LIMIT as i64
        {
            self.delta_time.set(elapsed as f64 * 0.001);
        }
    }
    pub fn read_delta_time(&self) -> f64 {
        self.ensure_started();
        self.stop();
        self.compute_delta_time();
        self.swap();
        self.delta_time.get()
    }
}
