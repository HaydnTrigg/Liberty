use std::rc::Rc;

use super::{FxCurveRamp, FxEasing, FxRampSingle};

pub(crate) type FxRampSingleRamp = FxCurveRamp<FxRampSingle>;

impl FxCurveRamp<FxRampSingle> {
    pub fn constant(value: f32) -> FxRampSingleRamp {
        let curve = FxRampSingle::new();
        curve.set_easing(FxEasing::Smooth);
        curve.add_key(0.0, value);
        let ramp = FxRampSingleRamp::new();
        ramp.add_key(0.0, Rc::new(curve));
        ramp
    }
}
