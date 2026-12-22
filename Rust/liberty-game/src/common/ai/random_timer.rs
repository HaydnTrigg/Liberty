use crate::GameRandom;

#[derive(Clone, Copy, Default)]
pub struct RandomTimer {
    pub time: f32,
    pub period: f32,
}

impl RandomTimer {
    pub fn new() -> Self {
        RandomTimer {
            time: 0.0,
            period: 1.0,
        }
    }
    pub fn start(&mut self, period: f32) {
        self.period = period;
        self.time = self.period * GameRandom::next_single();
    }
    pub fn update(&mut self, delta_time: f32) -> bool {
        self.time += delta_time;
        if self.time > self.period {
            self.time %= self.period;
            return true;
        }
        false
    }
}
