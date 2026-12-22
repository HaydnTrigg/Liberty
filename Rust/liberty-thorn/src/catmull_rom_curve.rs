use crate::{ParameterCurve, ParameterCurveBase};

pub struct CatmullRomCurve {
    base: ParameterCurveBase,
}

impl CatmullRomCurve {
    pub fn new() -> CatmullRomCurve {
        CatmullRomCurve {
            base: ParameterCurveBase::new(),
        }
    }

    fn spline(point0: f64, point1: f64, point2: f64, point3: f64, fraction: f64) -> f32 {
        let fraction_squared = fraction * fraction;
        let fraction_cubed = fraction * fraction_squared;
        (((fraction_cubed * (-point0 + (point1 * 3.0) - (point2 * 3.0) + point3))
            + (fraction_squared * ((point0 * 2.0) - (point1 * 5.0) + (point2 * 4.0) - point3))
            + (fraction * (-point0 + point2))
            + (point1 * 2.0))
            * 0.5) as f32
    }
}

impl Default for CatmullRomCurve {
    fn default() -> CatmullRomCurve {
        CatmullRomCurve::new()
    }
}

impl ParameterCurve for CatmullRomCurve {
    fn base(&self) -> &ParameterCurveBase {
        &self.base
    }

    fn evaluate(&self, time: f32) -> f32 {
        let sorted = self.base.sorted_keys().clone();
        for key_index in 0..sorted.len() {
            let key = sorted[key_index];
            if key.time > time {
                if key_index == 0 {
                    break;
                }

                let previous = sorted[key_index - 1];
                let point1 = previous.value;
                let point2 = key.value;
                let point0 = if key_index >= 2 {
                    sorted[key_index - 2].value
                } else {
                    point1
                };
                let point3 = if key_index + 1 < sorted.len() {
                    sorted[key_index + 1].value
                } else {
                    point2
                };

                let fraction = ((time as f64 - previous.time as f64)
                    / (key.time as f64 - previous.time as f64))
                    as f32;
                return CatmullRomCurve::spline(
                    point0 as f64,
                    point1 as f64,
                    point2 as f64,
                    point3 as f64,
                    fraction as f64,
                );
            }
            if key.time == time {
                return key.value;
            }
        }
        0.0
    }
}
