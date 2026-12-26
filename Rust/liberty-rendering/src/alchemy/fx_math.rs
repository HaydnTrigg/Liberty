use std::cmp::Ordering;

use liberty_files::ini::Numbers;
use liberty_platform::DacomCrc;
use std::f32::consts::PI;

use super::{FxRandom, FxSphere};
use glam::Vec3;

pub(crate) struct FxMath;

impl FxMath {
    pub fn crc(text: Option<&str>) -> u32 {
        match text {
            None => 0,
            Some(text) => DacomCrc::compute_case_sensitive(text),
        }
    }

    pub fn random_direction() -> Vec3 {
        let y = (FxRandom::next() - 0.5) * 2.0;
        let x = (FxRandom::next() - 0.5) * 2.0;
        let z = (FxRandom::next() - 0.5) * 2.0;
        Vec3::new(x, y, z).normalize()
    }

    pub fn cone_direction(min_angle: f32, angle_range: f32) -> Vec3 {
        let azimuth = FxRandom::next() * (2.0 * PI);
        let polar = FxRandom::next() * angle_range + min_angle;
        let (sin_polar, cos_polar) = polar.sin_cos();
        let (sin_azimuth, cos_azimuth) = azimuth.sin_cos();
        Vec3::new(
            cos_azimuth * sin_polar,
            cos_polar,
            -(sin_azimuth * sin_polar),
        )
    }

    pub fn grow_sphere(sphere: &mut FxSphere, other: &FxSphere) {
        let mut offset = other.center - sphere.center;
        let distance = offset.length();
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
