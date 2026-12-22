use std::cell::{Cell, RefCell};
use std::cmp::Ordering;

use super::{FxAnimatedKey, FxExtendMode, IFxScalarCurve};

const STEP_SLOPE: u32 = 0xFFFFFFFF;

#[derive(Clone, Copy)]
struct HermiteKey {
    value: f32,
    time: f32,
    slope_in: f32,
    slope_out: f32,
}

impl HermiteKey {
    fn is_step(&self) -> bool {
        self.slope_out.to_bits() == STEP_SLOPE
    }
}

pub(crate) struct FxAnimatedSingle {
    default_value: Cell<f32>,
    keys: RefCell<Option<Vec<HermiteKey>>>,
    extend_before: Cell<FxExtendMode>,
    extend_after: Cell<FxExtendMode>,
}

impl FxAnimatedSingle {
    pub fn new() -> FxAnimatedSingle {
        FxAnimatedSingle {
            default_value: Cell::new(1.0),
            keys: RefCell::new(None),
            extend_before: Cell::new(FxExtendMode::Constant),
            extend_after: Cell::new(FxExtendMode::Constant),
        }
    }

    pub fn key_count(&self) -> i32 {
        self.keys
            .borrow()
            .as_ref()
            .map_or(0, |keys| keys.len() as i32)
    }

    pub fn default_value(&self) -> f32 {
        self.default_value.get()
    }

    pub fn set_default_value(&self, value: f32) {
        self.default_value.set(value);
    }

    pub fn clear(&self) {
        if let Some(keys) = self.keys.borrow_mut().as_mut() {
            keys.clear();
        }
    }

    pub fn add_key(&self, time: f32, key: &FxAnimatedKey) {
        let mut slot = self.keys.borrow_mut();
        let keys = slot.get_or_insert_with(Vec::new);
        let hermite = HermiteKey {
            value: key.value,
            time,
            slope_in: key.slope_in,
            slope_out: key.slope_out,
        };
        let mut index = 0;
        while index < keys.len()
            && time
                .partial_cmp(&keys[index].time)
                .is_none_or(Ordering::is_gt)
        {
            index += 1;
        }
        keys.insert(index, hermite);
    }

    pub fn get_key_time(&self, index: i32) -> f32 {
        match self.keys.borrow().as_ref() {
            Some(keys) => keys[index as usize].time,
            None => 0.0,
        }
    }

    pub fn get_key(&self, index: i32) -> FxAnimatedKey {
        match self.keys.borrow().as_ref() {
            None => FxAnimatedKey::default(),
            Some(keys) => {
                let hermite = keys[index as usize];
                FxAnimatedKey {
                    value: hermite.value,
                    slope_in: hermite.slope_in,
                    slope_out: hermite.slope_out,
                }
            }
        }
    }

    pub fn set_extrapolation(&self, flags: u32) -> bool {
        if self.keys.borrow().is_none() {
            return false;
        }
        self.extend_before.set(FxExtendMode((flags & 0x0F) as i32));
        self.extend_after
            .set(FxExtendMode(((flags & 0xF0) >> 4) as i32));
        true
    }

    fn has_linear_bit(mode: FxExtendMode) -> bool {
        (mode.0 & FxExtendMode::Linear.0) != 0
    }

    pub fn sample(&self, time: f32) -> f32 {
        match self.keys.borrow().as_ref() {
            Some(keys) if !keys.is_empty() => self.evaluate(keys, time),
            _ => self.default_value.get(),
        }
    }

    fn truncate_to_int(value: f32) -> i32 {
        if !(value > -9.2e18 && value < 9.2e18) {
            0
        } else {
            (value as i64) as i32
        }
    }

    fn evaluate(&self, keys: &[HermiteKey], time: f32) -> f32 {
        let mut time = time;
        let first_key = keys[0];
        let extend_before = self.extend_before.get();
        let extend_after = self.extend_after.get();
        if keys.len() == 1 {
            if time == first_key.time
                || (time < first_key.time && !Self::has_linear_bit(extend_before))
            {
                return first_key.value;
            }
            if time > first_key.time && !Self::has_linear_bit(extend_after) {
                return first_key.value;
            }
        }

        let segments = keys.len() as i32 - 1;
        let last_key = keys[segments as usize];
        let first_time = first_key.time;
        let last_time = last_key.time;
        let length = last_time - first_time;
        let mut offset = 0.0;

        if time < first_time || time > last_time {
            let before = time < first_time;
            let mode = if before { extend_before } else { extend_after };
            if mode == FxExtendMode::Constant {
                return if before {
                    first_key.value
                } else {
                    last_key.value
                };
            }

            let time_into_cycle = (time - first_time) % length;
            let mut curve_lengths = (time - first_time) / length;
            if curve_lengths < 0.0 {
                curve_lengths -= 1.0;
            }
            let whole_cycles = Self::truncate_to_int(curve_lengths) as f32;

            match mode {
                FxExtendMode::Repeat => {
                    time = if before {
                        time_into_cycle + last_time
                    } else {
                        time_into_cycle + first_time
                    };
                }
                FxExtendMode::Offset => {
                    time = if before {
                        time_into_cycle + last_time
                    } else {
                        time_into_cycle + first_time
                    };
                    offset = (last_key.value - first_key.value) * whole_cycles;
                }
                FxExtendMode::Oscillate => {
                    if before {
                        time = if (Self::truncate_to_int(whole_cycles) & 1) != 0 {
                            first_time - time_into_cycle
                        } else {
                            time_into_cycle + last_time
                        };
                    } else {
                        time = if (Self::truncate_to_int(whole_cycles) & 1) != 0 {
                            last_time - time_into_cycle
                        } else {
                            time_into_cycle + first_time
                        };
                    }
                }
                FxExtendMode::Linear => {
                    return if before {
                        first_key.value - (first_key.time - time) * first_key.slope_in
                    } else {
                        last_key.value - (last_key.time - time) * last_key.slope_out
                    };
                }
                _ => {}
            }
        }

        let mut key = Self::truncate_to_int((time - first_time) / length * segments as f32)
            .clamp(0, segments);
        let start_index;
        let end_index;
        if keys[key as usize].time > time {
            while key > 0 {
                if keys[key as usize].time < time {
                    break;
                }
                key -= 1;
            }
            start_index = key;
            end_index = key + 1;
        } else {
            while key <= segments {
                if keys[key as usize].time > time {
                    break;
                }
                key += 1;
            }
            end_index = key;
            start_index = key - 1;
            if end_index > segments && keys[start_index as usize].time != time {
                return keys[start_index as usize].value + offset;
            }
        }
        Self::calculate_hermite(keys, start_index, end_index, time) + offset
    }

    fn calculate_hermite(keys: &[HermiteKey], first: i32, second: i32, time: f32) -> f32 {
        let start_key = keys[first as usize];
        if start_key.time == time {
            return start_key.value;
        }
        let end_key = keys[second as usize];
        if end_key.time == time {
            return end_key.value;
        }
        let segment_length = end_key.time - start_key.time;
        let time = (time - start_key.time) / segment_length;
        if start_key.is_step() {
            return start_key.value;
        }
        let time_squared = time * time;
        let time_cubed = time * time_squared;
        let h00 = 2.0 * time_cubed - 3.0 * time_squared + 1.0;
        let h01 = 3.0 * time_squared - 2.0 * time_cubed;
        let h10 = time_cubed - 2.0 * time_squared + time;
        let h11 = time_cubed - time_squared;
        let mut result = h10 * start_key.slope_out * segment_length;
        result += h11 * end_key.slope_in * segment_length;
        result += h00 * start_key.value;
        result += h01 * end_key.value;
        result
    }
}

impl IFxScalarCurve for FxAnimatedSingle {
    fn sample(&self, time: f32) -> f32 {
        FxAnimatedSingle::sample(self, time)
    }
}
