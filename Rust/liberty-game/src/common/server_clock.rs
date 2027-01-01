use std::cell::RefCell;
use std::collections::VecDeque;

thread_local! {
    static SERVER_CLOCK: RefCell<ServerClock> = RefCell::new(ServerClock::new());
}

pub type WireTime = u32;

#[derive(Clone, Copy)]
struct ClockAnswer {
    sent: f64,
    received: f64,
    server: f64,
}

pub struct ServerClock {
    local: f64,
    offset: f64,
    synchronized: bool,
    render: f64,
    delay: f64,
    answers: VecDeque<ClockAnswer>,
    answer_count: u32,
    round_trip: f64,
    next_ping: f64,
    ping_count: u32,
    ages: VecDeque<f64>,
    age: f64,
    aged_at: f64,
    batch_time: f64,
    newest_batch_time: f64,
}

impl ServerClock {
    pub const TICK: f64 = 1.0 / 60.0;
    const ANSWERS: usize = 16;
    const FIRST_ANSWERS: u32 = 10;
    const FIRST_PING_PERIOD: f64 = 0.1;
    const PING_PERIOD: f64 = 1.0;
    const PING_SPREAD: f64 = 0.5;
    const GOLDEN_FRACTION: f64 = 0.618_033_988_749_895;
    const RESYNCHRONIZE_ERROR: f64 = 0.25;
    const MOST_AGE: f64 = 2.0;
    const RATE_GAIN: f64 = 0.5;
    const MOST_RATE: f64 = 0.005;
    const LEAST_DELAY: f64 = 2.0 * Self::TICK;
    const FIRST_DELAY: f64 = 3.0 * Self::TICK;
    const DELAY_MARGIN: f64 = 1.5 * Self::TICK;
    const DELAY_HYSTERESIS: f64 = 0.5 * Self::TICK;
    const AGE_PERIOD: f64 = 1.0;
    const AGE_PERIODS: usize = 8;

    fn new() -> Self {
        Self {
            local: 0.0,
            offset: 0.0,
            synchronized: false,
            render: 0.0,
            delay: Self::FIRST_DELAY,
            answers: VecDeque::new(),
            answer_count: 0,
            round_trip: 0.0,
            next_ping: 0.0,
            ping_count: 0,
            ages: VecDeque::new(),
            age: f64::NEG_INFINITY,
            aged_at: 0.0,
            batch_time: 0.0,
            newest_batch_time: f64::NEG_INFINITY,
        }
    }

    pub fn to_wire(time: f64) -> WireTime {
        (time / Self::TICK).round().max(0.0) as WireTime
    }

    pub fn from_wire(time: WireTime) -> f64 {
        f64::from(time) * Self::TICK
    }

    pub fn on_wire(time: f64) -> f64 {
        Self::from_wire(Self::to_wire(time))
    }

    pub fn reset() {
        SERVER_CLOCK.with(|cell| {
            let mut clock = cell.borrow_mut();
            let local = clock.local;
            *clock = Self::new();
            clock.local = local;
            clock.next_ping = local;
            clock.aged_at = local;
        });
    }

    pub fn advance(seconds: f64) {
        SERVER_CLOCK.with(|cell| cell.borrow_mut().step(seconds));
    }

    fn step(&mut self, seconds: f64) {
        self.local += seconds;
        if self.local - self.aged_at >= Self::AGE_PERIOD {
            self.close_age_period();
        }
        if !self.synchronized {
            return;
        }
        let error = self.target() - (self.render + seconds);
        if error.abs() > Self::RESYNCHRONIZE_ERROR {
            self.render = self.target();
        } else {
            let rate = (error * Self::RATE_GAIN).clamp(-Self::MOST_RATE, Self::MOST_RATE);
            self.render += seconds * (1.0 + rate);
        }
    }

    fn target(&self) -> f64 {
        self.local + self.offset - self.delay
    }

    fn close_age_period(&mut self) {
        self.aged_at = self.local;
        if self.age == f64::NEG_INFINITY {
            return;
        }
        self.ages.push_back(self.age);
        self.age = f64::NEG_INFINITY;
        while self.ages.len() > Self::AGE_PERIODS {
            self.ages.pop_front();
        }
        let mut ages: Vec<f64> = self.ages.iter().copied().collect();
        ages.sort_by(|a, b| b.total_cmp(a));
        let age = ages[ages.len().min(2) - 1];
        let wanted = (age + Self::DELAY_MARGIN).max(Self::LEAST_DELAY);
        if wanted > self.delay || wanted < self.delay - Self::DELAY_HYSTERESIS {
            self.delay = wanted;
        }
    }

    pub fn ping() -> Option<f64> {
        SERVER_CLOCK.with(|cell| {
            let mut clock = cell.borrow_mut();
            if clock.local < clock.next_ping {
                return None;
            }
            let period = if clock.answer_count < Self::FIRST_ANSWERS {
                Self::FIRST_PING_PERIOD
            } else {
                Self::PING_PERIOD
            };
            clock.ping_count = clock.ping_count.wrapping_add(1);
            let spread = (f64::from(clock.ping_count) * Self::GOLDEN_FRACTION).fract();
            clock.next_ping = clock.local + period * (1.0 + spread * Self::PING_SPREAD);
            Some(clock.local)
        })
    }

    pub fn answered(sent: f64, server_time: f64) {
        SERVER_CLOCK.with(|cell| cell.borrow_mut().answer(sent, server_time));
    }

    fn answer(&mut self, sent: f64, server: f64) {
        if sent > self.local {
            return;
        }
        self.answers.push_back(ClockAnswer {
            sent,
            received: self.local,
            server,
        });
        self.answer_count = self.answer_count.saturating_add(1);
        self.round_trip = self.local - sent;
        let mut low = f64::NEG_INFINITY;
        let mut high = f64::INFINITY;
        let mut kept = 0;
        for answer in self.answers.iter().rev() {
            let earliest = low.max(answer.server - answer.received);
            let latest = high.min(answer.server - answer.sent);
            if earliest > latest {
                break;
            }
            low = earliest;
            high = latest;
            kept += 1;
        }
        while self.answers.len() > kept.min(Self::ANSWERS) {
            self.answers.pop_front();
        }
        let offset = (low + high) / 2.0;
        if !self.synchronized || (offset - self.offset).abs() > Self::RESYNCHRONIZE_ERROR {
            self.synchronize(offset);
        } else {
            self.offset = offset;
        }
    }

    fn synchronize(&mut self, offset: f64) {
        self.offset = offset;
        self.synchronized = true;
        self.ages.clear();
        self.age = f64::NEG_INFINITY;
        self.render = self.target();
    }

    pub fn receive(server_time: f64) {
        SERVER_CLOCK.with(|cell| {
            let mut clock = cell.borrow_mut();
            clock.batch_time = server_time;
            let age = clock.local + clock.offset - server_time;
            if !clock.synchronized || age < -Self::RESYNCHRONIZE_ERROR || age > Self::MOST_AGE {
                let offset = server_time - clock.local;
                clock.answers.clear();
                clock.synchronize(offset);
                clock.newest_batch_time = server_time;
            } else if server_time >= clock.newest_batch_time {
                clock.newest_batch_time = server_time;
                clock.age = clock.age.max(age);
            }
        });
    }

    pub fn render_time() -> f64 {
        SERVER_CLOCK.with(|cell| cell.borrow().render)
    }

    pub fn server_now() -> f64 {
        SERVER_CLOCK.with(|cell| {
            let clock = cell.borrow();
            clock.local + clock.offset
        })
    }

    pub fn delay() -> f64 {
        SERVER_CLOCK.with(|cell| cell.borrow().delay)
    }

    pub fn round_trip() -> f64 {
        SERVER_CLOCK.with(|cell| cell.borrow().round_trip)
    }

    pub fn answer_count() -> u32 {
        SERVER_CLOCK.with(|cell| cell.borrow().answer_count)
    }

    pub fn batch_time() -> f64 {
        SERVER_CLOCK.with(|cell| cell.borrow().batch_time)
    }
}
