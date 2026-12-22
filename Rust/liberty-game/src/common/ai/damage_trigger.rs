#[derive(Clone, Copy, Default)]
pub struct DamageTrigger {
    pub active: bool,
    pub threshold: f32,
    pub duration: f32,
    pub elapsed: f32,
}

impl DamageTrigger {
    pub fn new() -> Self {
        Self {
            active: false,
            threshold: 100.0,
            duration: 1.0,
            elapsed: 0.0,
        }
    }
    pub fn set(&mut self, new_threshold: f32, new_duration: f32) {
        self.threshold = new_threshold;
        self.duration = new_duration;
    }
    pub fn update(&mut self, delta_time: f32, damage: f32) {
        if damage > 0.0 && damage > self.threshold {
            self.active = true;
        }
        if self.active {
            self.elapsed += delta_time;
            if self.elapsed <= self.duration {
                return;
            }
            self.elapsed = 0.0;
            self.active = false;
        }
    }
}
