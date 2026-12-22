use std::cmp::Ordering;

use liberty_engine::mathematics::{FastMath, MathConstants, Vector};
use liberty_files::ini::Numbers;
use liberty_platform::{DacomCrc, FloatConversion};

use super::{FxRandom, FxSphere};

pub(crate) struct FxMath;

impl FxMath {
    pub fn crc(text: Option<&str>) -> u32 {
        match text {
            None => 0,
            Some(text) => DacomCrc::compute_case_sensitive(text),
        }
    }

    pub fn sin_cos(angle: f32) -> (f32, f32) {
        let angle_sign = angle.to_bits() & 0x80000000;
        let quarters = angle.abs() * 0.63661975;
        let cos_quarters = quarters + 1.0;
        let cos_turns = FloatConversion::double_to_int(f64::from(cos_quarters));
        let sin_turns = FloatConversion::double_to_int(f64::from(quarters));

        let cos_sign = ((cos_turns as u32) << 30) & 0x80000000;
        let sin_sign = (((sin_turns as u32) << 30) & 0x80000000) ^ angle_sign;

        let mut cos_fraction = cos_quarters - cos_turns as f32;
        if (cos_turns & 1) != 0 {
            cos_fraction = 1.0 - cos_fraction;
        }
        let mut sin_fraction = quarters - sin_turns as f32;
        if (sin_turns & 1) != 0 {
            sin_fraction = 1.0 - sin_fraction;
        }
        (
            Self::quarter_turn_sine(cos_fraction, cos_sign),
            Self::quarter_turn_sine(sin_fraction, sin_sign),
        )
    }

    fn quarter_turn_sine(fraction: f32, sign: u32) -> f32 {
        let fraction_squared = fraction * fraction;
        let polynomial = ((fraction_squared * -0.004_681_754 + 0.079692625) * fraction_squared
            + -0.645_964_1)
            * fraction_squared
            + 1.5707964;
        polynomial * f32::from_bits(fraction.to_bits() | sign)
    }

    pub fn fast_normalize(direction: &mut Vector) {
        *direction *= FastMath::inverse_square_root(direction.magnitude_squared());
    }

    pub fn random_direction() -> Vector {
        let y = (FxRandom::next() - 0.5) * 2.0;
        let x = (FxRandom::next() - 0.5) * 2.0;
        let z = (FxRandom::next() - 0.5) * 2.0;
        let mut direction = Vector::new(x, y, z);
        Self::fast_normalize(&mut direction);
        direction
    }

    pub fn cone_direction(min_angle: f32, angle_range: f32) -> Vector {
        let azimuth = FxRandom::next() * (2.0 * MathConstants::PI);
        let polar = FxRandom::next() * angle_range + min_angle;
        let sin_polar = f64::from(polar).sin();
        Vector::new(
            (f64::from(azimuth).cos() * sin_polar) as f32,
            f64::from(polar).cos() as f32,
            (-(f64::from(azimuth).sin() * sin_polar)) as f32,
        )
    }

    pub fn grow_sphere(sphere: &mut FxSphere, other: &FxSphere) {
        let mut offset = other.center - sphere.center;
        let distance = FastMath::length(offset);
        if distance + sphere.radius < other.radius {
            *sphere = *other;
        } else if (other.radius + distance).partial_cmp(&sphere.radius) != Some(Ordering::Less) {
            let radius = (other.radius + sphere.radius + distance) * 0.5;
            if distance.partial_cmp(&0.000001).is_none_or(Ordering::is_gt) {
                offset /= distance;
                sphere.center += offset * (radius - sphere.radius);
            }
            sphere.radius = radius;
        }
    }

    pub fn frame_number(frame_count: u32, position: f32) -> i32 {
        Numbers::truncate_to_int(f64::from(frame_count.wrapping_sub(1) as f32 * position))
    }

    pub fn alpha_bits(alpha: f32) -> u32 {
        (Numbers::truncate_to_int(f64::from(alpha * 255.0)) as u32) << 24
    }
}
