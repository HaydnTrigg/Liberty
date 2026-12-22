use super::{FxCurveRamp, IFxScalarCurve};

impl<TCurve: IFxScalarCurve> FxCurveRamp<TCurve> {
    pub fn sample(&self, parameter: f32, time: f32) -> f32 {
        if self.key_count() == 0 {
            return 0.0;
        }
        let (interpolate, lower) = self.find(parameter);
        if !interpolate {
            return self.get_key_curve(lower).sample(time);
        }
        let upper_sample = self.get_key_curve(lower + 1).sample(time);
        let lower_sample = self.get_key_curve(lower).sample(time);
        let weight = self.weight(lower, parameter, lower_sample, upper_sample);
        upper_sample * weight + lower_sample * (1.0 - weight)
    }
}
