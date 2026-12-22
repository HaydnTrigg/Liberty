use std::ops::Deref;

use super::{FxColors, FxEasing, FxLeafRamp};

pub(crate) struct FxRampColor {
    ramp: FxLeafRamp<u32>,
}

impl Deref for FxRampColor {
    type Target = FxLeafRamp<u32>;

    fn deref(&self) -> &FxLeafRamp<u32> {
        &self.ramp
    }
}

impl FxRampColor {
    pub fn new() -> FxRampColor {
        FxRampColor {
            ramp: FxLeafRamp::new(),
        }
    }

    pub fn add_key(&self, time: f32, red: f32, green: f32, blue: f32) {
        self.add_value(time, FxColors::pack(red, green, blue));
    }

    pub fn sample(&self, time: f32) -> (f32, f32, f32) {
        FxColors::unpack(self.sample_packed(time))
    }

    pub fn sample_packed(&self, time: f32) -> u32 {
        if self.key_count() == 0 {
            return 0;
        }
        let (interpolate, lower, fraction, color) = self.find(time);
        if !interpolate {
            return color;
        }
        self.ease(self.key_value(lower), self.key_value(lower + 1), fraction)
    }

    fn ease(&self, start: u32, end: u32, fraction: f32) -> u32 {
        match self.easing() {
            FxEasing::Step => start,
            FxEasing::EaseIn => FxColors::mix(start, end, fraction * fraction),
            FxEasing::EaseOut => {
                FxColors::mix(start, end, 1.0 - (1.0 - fraction) * (1.0 - fraction))
            }
            FxEasing::Smooth => FxColors::mix_smooth(start, end, fraction),
            FxEasing::InRising => FxColors::mix(
                start,
                end,
                if start < end {
                    fraction * fraction
                } else {
                    1.0 - (1.0 - fraction) * (1.0 - fraction)
                },
            ),
            FxEasing::InFalling => FxColors::mix(
                start,
                end,
                if end < start {
                    fraction * fraction
                } else {
                    1.0 - (1.0 - fraction) * (1.0 - fraction)
                },
            ),
            _ => FxColors::mix(start, end, fraction),
        }
    }
}
