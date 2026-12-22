use std::cell::RefCell;
use std::cmp::Ordering;

use liberty_platform::FloatConversion;

use crate::{ParameterCurve, ParameterCurveBase};

const HOLD_VALUE_BITS: i32 = -1;

#[derive(Clone, Copy)]
struct HermiteKey {
    value: f32,
    time: f32,
    in_tangent: f32,
    out_tangent: f32,
}

pub struct FreeFormCurve {
    base: ParameterCurveBase,
    curve: RefCell<Vec<HermiteKey>>,
}

impl FreeFormCurve {
    pub fn new() -> FreeFormCurve {
        let curve = FreeFormCurve {
            base: ParameterCurveBase::new(),
            curve: RefCell::new(Vec::new()),
        };
        curve.update();
        curve
    }

    fn hermite(start: &HermiteKey, end: &HermiteKey, time: f32) -> f32 {
        if end.time == time {
            return end.value;
        }

        if start.out_tangent.to_bits() as i32 == HOLD_VALUE_BITS {
            return start.value;
        }

        let duration = end.time as f64 - start.time as f64;
        let fraction = (time as f64 - start.time as f64) / duration;
        let fraction_squared = fraction * fraction;
        let fraction_cubed = fraction * fraction_squared;

        let h00 = 2.0 * fraction_cubed - 3.0 * fraction_squared + 1.0;
        let h01 = 3.0 * fraction_squared - 2.0 * fraction_cubed;
        let h10 = fraction_cubed - 2.0 * fraction_squared + fraction;
        let h11 = fraction_cubed - fraction_squared;

        let mut result = h10 * start.out_tangent as f64 * duration;
        result += h11 * end.in_tangent as f64 * duration;
        result += h00 * start.value as f64;
        result += h01 * end.value as f64;

        result as f32
    }
}

impl Default for FreeFormCurve {
    fn default() -> FreeFormCurve {
        FreeFormCurve::new()
    }
}

impl ParameterCurve for FreeFormCurve {
    fn base(&self) -> &ParameterCurveBase {
        &self.base
    }

    fn evaluate(&self, time: f32) -> f32 {
        let curve = self.curve.borrow();
        if curve.is_empty() {
            return 0.0;
        }

        let last = curve.len() as i32 - 1;
        if last == 0 {
            return curve[0].value;
        }

        let first_time = curve[0].time;
        let last_time = curve[last as usize].time;

        if time < first_time {
            return curve[0].value;
        }
        if time > last_time {
            return curve[last as usize].value;
        }

        let mut key = FloatConversion::double_to_int(
            (time as f64 - first_time as f64) / (last_time as f64 - first_time as f64)
                * last as f64,
        )
        .clamp(0, last);

        let segment_start = if curve[key as usize].time > time {
            while key > 0 {
                if curve[key as usize].time < time {
                    break;
                }
                key -= 1;
            }
            key
        } else {
            while key <= last {
                if curve[key as usize].time > time {
                    break;
                }
                key += 1;
            }
            key - 1
        };

        if curve[segment_start as usize].time == time || segment_start >= last {
            return curve[segment_start as usize].value;
        }

        FreeFormCurve::hermite(
            &curve[segment_start as usize],
            &curve[segment_start as usize + 1],
            time,
        )
    }

    fn update(&self) {
        self.base.sort_keys();

        let keys: Vec<_> = self.base.keys().values().copied().collect();
        let mut curve = self.curve.borrow_mut();
        curve.clear();
        for key in keys {
            let mut index = 0;
            while index < curve.len()
                && key
                    .time
                    .partial_cmp(&curve[index].time)
                    .is_none_or(Ordering::is_gt)
            {
                index += 1;
            }
            curve.insert(
                index,
                HermiteKey {
                    value: key.value,
                    time: key.time,
                    in_tangent: key.in_tangent,
                    out_tangent: key.out_tangent,
                },
            );
        }
    }
}
