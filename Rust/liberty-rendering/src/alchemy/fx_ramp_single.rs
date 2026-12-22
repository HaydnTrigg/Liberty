use std::ops::Deref;

use super::{FxEasing, FxLeafRamp, IFxScalarCurve};

pub(crate) struct FxRampSingle {
    ramp: FxLeafRamp<f32>,
}

impl Deref for FxRampSingle {
    type Target = FxLeafRamp<f32>;

    fn deref(&self) -> &FxLeafRamp<f32> {
        &self.ramp
    }
}

impl FxRampSingle {
    pub fn new() -> FxRampSingle {
        FxRampSingle {
            ramp: FxLeafRamp::new(),
        }
    }

    pub fn add_key(&self, time: f32, value: f32) {
        self.add_value(time, value);
    }

    pub fn sample(&self, time: f32) -> f32 {
        if self.key_count() == 0 {
            return 0.0;
        }
        let (interpolate, lower, fraction, value) = self.find(time);
        if !interpolate {
            return value;
        }
        self.ease(self.key_value(lower), self.key_value(lower + 1), fraction)
    }

    fn ease(&self, start: f32, end: f32, fraction: f32) -> f32 {
        let eased;
        match self.easing() {
            FxEasing::Step => return start,
            FxEasing::EaseIn => return (end - start) * (fraction * fraction) + start,
            FxEasing::EaseOut => {
                return (1.0 - (1.0 - fraction) * (1.0 - fraction)) * (end - start) + start;
            }
            FxEasing::Smooth => {
                return (end - start) * ((fraction * -2.0 + 3.0) * fraction * fraction) + start;
            }
            FxEasing::InRising => {
                eased = if start < end {
                    fraction * fraction
                } else {
                    1.0 - (1.0 - fraction) * (1.0 - fraction)
                };
                return eased * (end - start) + start;
            }
            FxEasing::InFalling => {
                eased = if end < start {
                    fraction * fraction
                } else {
                    1.0 - (1.0 - fraction) * (1.0 - fraction)
                };
                return eased * (end - start) + start;
            }
            _ => {}
        }
        (end - start) * fraction + start
    }
}

impl IFxScalarCurve for FxRampSingle {
    fn sample(&self, time: f32) -> f32 {
        FxRampSingle::sample(self, time)
    }
}
