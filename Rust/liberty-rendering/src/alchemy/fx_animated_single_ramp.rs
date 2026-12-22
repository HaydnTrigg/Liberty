use std::rc::Rc;

use super::{FxAnimatedSingle, FxCurveRamp};

pub(crate) type FxAnimatedSingleRamp = FxCurveRamp<FxAnimatedSingle>;

impl FxCurveRamp<FxAnimatedSingle> {
    pub fn constant(value: f32) -> FxAnimatedSingleRamp {
        let ramp = FxAnimatedSingleRamp::new();
        let curve = FxAnimatedSingle::new();
        curve.set_default_value(value);
        ramp.add_key(0.0, Rc::new(curve));
        ramp
    }
}
