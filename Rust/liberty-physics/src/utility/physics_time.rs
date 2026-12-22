use std::ops::{Add, AddAssign, Sub};

use liberty_platform::FloatConversion;

#[derive(Clone, Copy, Debug, Default)]
pub struct PhysicsTime {
    seconds: f32,
    sub_seconds: f32,
}

impl PhysicsTime {
    pub fn new(time: f32) -> PhysicsTime {
        let whole = FloatConversion::float_to_int(time);
        PhysicsTime {
            seconds: whole as f32,
            sub_seconds: time - whole as f32,
        }
    }

    pub fn seconds(&self) -> f32 {
        self.seconds
    }

    pub fn time(&self) -> f32 {
        self.seconds + self.sub_seconds
    }
}

impl AddAssign<f32> for PhysicsTime {
    fn add_assign(&mut self, delta: f32) {
        self.sub_seconds += delta;
        while self.sub_seconds > 1.0 {
            self.seconds += 1.0;
            self.sub_seconds -= 1.0;
        }
    }
}

impl Sub for PhysicsTime {
    type Output = f32;

    fn sub(self, right: PhysicsTime) -> f32 {
        (self.seconds - right.seconds) + self.sub_seconds - right.sub_seconds
    }
}

impl Add<f32> for PhysicsTime {
    type Output = PhysicsTime;

    fn add(self, delta: f32) -> PhysicsTime {
        let mut result = PhysicsTime {
            seconds: self.seconds,
            sub_seconds: self.sub_seconds + delta,
        };
        while result.sub_seconds > 1.0 {
            result.seconds += 1.0;
            result.sub_seconds -= 1.0;
        }
        result
    }
}

impl From<f32> for PhysicsTime {
    fn from(time: f32) -> PhysicsTime {
        PhysicsTime::new(time)
    }
}
