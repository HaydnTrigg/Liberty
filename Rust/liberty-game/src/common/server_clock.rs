use liberty_platform::clock;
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
    last_step: f64,
    advanced_at: f64,
    offset: f64,
    synchronized: bool,
    render: f64,
    rate: f64,
    delay: f64,
    answers: VecDeque<ClockAnswer>,
    answer_count: u32,
    round_trip: f64,
    next_ping: f64,
    ping_count: u32,
    ages: VecDeque<(f64, f64)>,
    aged_at: f64,
    settle_until: f64,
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
    const HITCH: f64 = 0.1;
    const RATE_GAIN: f64 = 0.5;
    const RATE_TIME: f64 = 0.5;
    const MOST_RATE: f64 = 0.005;
    const LEAST_DELAY: f64 = 2.0 * Self::TICK;
    const DELAY_MARGIN: f64 = 1.5 * Self::TICK;
    const DELAY_RISE: f64 = 0.5 * Self::TICK;
    const DELAY_FALL: f64 = 1.5 * Self::TICK;
    const AGE_PERIOD: f64 = 1.0;
    const AGE_WINDOW: f64 = 8.0;
    const AGE_SHARE: f64 = 0.95;
    const SETTLE_TIME: f64 = 2.5;

    fn new() -> Self {
        Self {
            local: 0.0,
            last_step: 0.0,
            advanced_at: clock::timestamp(),
            offset: 0.0,
            synchronized: false,
            render: 0.0,
            rate: 0.0,
            delay: Self::LEAST_DELAY,
            answers: VecDeque::new(),
            answer_count: 0,
            round_trip: 0.0,
            next_ping: 0.0,
            ping_count: 0,
            ages: VecDeque::new(),
            aged_at: 0.0,
            settle_until: 0.0,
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
            let advanced_at = clock.advanced_at;
            *clock = Self::new();
            clock.local = local;
            clock.advanced_at = advanced_at;
            clock.next_ping = local;
            clock.aged_at = local;
        });
    }

    pub fn advance(seconds: f64) {
        SERVER_CLOCK.with(|cell| cell.borrow_mut().step(seconds));
    }

    fn step(&mut self, seconds: f64) {
        self.local += seconds;
        self.advanced_at = clock::timestamp();
        self.last_step = seconds;
        if self.local - self.aged_at >= Self::AGE_PERIOD {
            self.close_age_period();
        }
        if !self.synchronized {
            return;
        }
        let error = self.target() - (self.render + seconds);
        if error.abs() > Self::RESYNCHRONIZE_ERROR
            || self.answer_count < Self::FIRST_ANSWERS
            || self.local < self.settle_until
        {
            self.render = self.target();
            self.rate = 0.0;
        } else {
            let rate = (error * Self::RATE_GAIN).clamp(-Self::MOST_RATE, Self::MOST_RATE);
            self.rate += (rate - self.rate) * (seconds / Self::RATE_TIME).min(1.0);
            self.render += seconds * (1.0 + self.rate);
        }
    }

    pub fn hold() {
        SERVER_CLOCK.with(|cell| cell.borrow_mut().advanced_at = clock::timestamp());
    }

    fn now(&self) -> f64 {
        self.local + (clock::timestamp() - self.advanced_at).max(0.0)
    }

    fn target(&self) -> f64 {
        self.local + self.offset - self.delay
    }

    fn close_age_period(&mut self) {
        self.aged_at = self.local;
        while self
            .ages
            .front()
            .is_some_and(|(time, _)| self.local - time > Self::AGE_WINDOW)
        {
            self.ages.pop_front();
        }
        if self.ages.is_empty() {
            return;
        }
        let mut ages: Vec<f64> = self.ages.iter().map(|(_, age)| *age).collect();
        ages.sort_by(f64::total_cmp);
        let age = ages[((ages.len() - 1) as f64 * Self::AGE_SHARE) as usize];
        let wanted = (age + Self::DELAY_MARGIN).max(Self::LEAST_DELAY);
        if self.local < self.settle_until
            || wanted > self.delay + Self::DELAY_RISE
            || wanted < self.delay - Self::DELAY_FALL
        {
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
            Some(clock.now())
        })
    }

    pub fn answered(sent: f64, server_time: f64) {
        SERVER_CLOCK.with(|cell| cell.borrow_mut().answer(sent, server_time));
    }

    fn answer(&mut self, sent: f64, server: f64) {
        let received = self.now();
        if sent > received {
            return;
        }
        self.answers.push_back(ClockAnswer {
            sent,
            received,
            server,
        });
        self.answer_count = self.answer_count.saturating_add(1);
        self.round_trip = received - sent;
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
        self.rate = 0.0;
        self.ages.clear();
        self.render = self.target();
    }

    pub fn receive(server_time: f64) {
        SERVER_CLOCK.with(|cell| {
            let mut clock = cell.borrow_mut();
            clock.batch_time = server_time;
            let age = clock.local + clock.offset - server_time;
            if !clock.synchronized || age < -Self::RESYNCHRONIZE_ERROR {
                let offset = server_time - clock.local;
                clock.answers.clear();
                clock.synchronize(offset);
                clock.newest_batch_time = server_time;
            } else if server_time >= clock.newest_batch_time {
                clock.newest_batch_time = server_time;
                if clock.last_step <= Self::HITCH {
                    let local = clock.local;
                    if clock.ages.is_empty() {
                        clock.settle_until = local + Self::SETTLE_TIME;
                    }
                    clock.ages.push_back((local, age));
                }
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
