pub struct FloatConversion;

impl FloatConversion {
    pub fn float_to_int(value: f32) -> i32 {
        if (-2147483648.0..2147483648.0).contains(&value) {
            value as i32
        } else {
            i32::MIN
        }
    }

    pub fn double_to_int(value: f64) -> i32 {
        if value > -2147483649.0 && value < 2147483648.0 {
            value as i32
        } else {
            i32::MIN
        }
    }

    pub fn float_to_int_rounded(value: f32) -> i32 {
        let rounded = value.round_ties_even();
        if (-2147483648.0..2147483648.0).contains(&rounded) {
            rounded as i32
        } else {
            i32::MIN
        }
    }

    pub fn float_to_long(value: f32) -> i64 {
        Self::double_to_long(f64::from(value))
    }

    pub fn double_to_long(value: f64) -> i64 {
        if (-9223372036854775808.0..9223372036854775808.0).contains(&value) {
            value as i64
        } else {
            i64::MIN
        }
    }
}
