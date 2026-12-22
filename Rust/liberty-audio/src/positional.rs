use crate::{SoundCone, SoundEmitter, Vector3};

pub struct Positional;

impl Positional {
    pub(crate) const THREE_D_LEVEL: f32 = 0.57735027;

    pub(crate) const SPEED_OF_SOUND: f32 = 359.0;

    pub(crate) const SILENT_DECIBELS: f32 = -100.0;

    pub const MAX_PAN_DECIBELS: f32 = 100.0;

    pub(crate) const MAX_DOPPLER_FACTOR: f32 = 10.0;

    pub(crate) const MAX_ROLLOFF_FACTOR: f32 = 10.0;

    pub(crate) fn decibels_to_amplitude(decibels: f32) -> f32 {
        if decibels <= Positional::SILENT_DECIBELS {
            return 0.0;
        }
        if decibels >= 0.0 {
            return 1.0;
        }
        10.0f32.powf(decibels / 20.0)
    }

    pub(crate) fn orthonormalize(front: &mut Vector3, top: &mut Vector3) {
        let mut length = Vector3::dot(*front, *front).sqrt();
        *front = if length < 1e-6 {
            Vector3::UNIT_Z
        } else {
            *front * (1.0 / length)
        };

        let mut perpendicular = *top - *front * Vector3::dot(*top, *front);
        length = Vector3::dot(perpendicular, perpendicular).sqrt();
        if length < 1e-6 {
            perpendicular = if front.y.abs() < 0.9 {
                Vector3::UNIT_Y
            } else {
                Vector3::UNIT_X
            };
            perpendicular -= *front * Vector3::dot(perpendicular, *front);
            length = Vector3::dot(perpendicular, perpendicular).sqrt();
        }
        *top = perpendicular * (1.0 / length);
    }

    pub(crate) fn distance_gain(mut distance: f32, emitter: &SoundEmitter, rolloff: f32) -> f32 {
        if emitter.mute_at_max_distance && distance > emitter.max_distance {
            return 0.0;
        }
        if distance > emitter.max_distance {
            distance = emitter.max_distance;
        }
        if distance <= emitter.min_distance || rolloff <= 0.0 {
            return 1.0;
        }
        emitter.min_distance / (emitter.min_distance + rolloff * (distance - emitter.min_distance))
    }

    pub(crate) fn cone_gain(offset: Vector3, distance: f32, emitter: &SoundEmitter) -> f32 {
        let outside_angle = emitter.cone_outside_angle.min(SoundCone::FULL_ANGLE);
        let inside_angle = emitter.cone_inside_angle.min(outside_angle);
        let orientation = emitter.cone_orientation;
        let length = Vector3::dot(orientation, orientation).sqrt();
        if inside_angle == SoundCone::FULL_ANGLE || length <= 0.0 || distance <= 0.0 {
            return 1.0;
        }

        let to_listener_cosine = -Vector3::dot(orientation, offset) / (length * distance);
        const RADIANS_PER_DEGREE: f32 = std::f32::consts::PI / 180.0;
        let inside_cosine = (0.5 * inside_angle as f32 * RADIANS_PER_DEGREE).cos();
        let outside_cosine = (0.5 * outside_angle as f32 * RADIANS_PER_DEGREE).cos();
        if to_listener_cosine >= inside_cosine {
            return 1.0;
        }
        if to_listener_cosine <= outside_cosine || inside_cosine <= outside_cosine {
            return Positional::decibels_to_amplitude(emitter.cone_outside_volume);
        }
        let fraction = (inside_cosine - to_listener_cosine) / (inside_cosine - outside_cosine);
        Positional::decibels_to_amplitude(fraction * emitter.cone_outside_volume)
    }

    pub(crate) fn stereo_gains(side: f32) -> (f32, f32) {
        let near_power = 2.0f32.powf(side.abs().asin() / (0.5 * std::f32::consts::PI) - 1.0);
        let near_gain = near_power.clamp(0.0, 1.0).sqrt();
        let far_gain = (1.0 - near_power).clamp(0.0, 1.0).sqrt();
        if side < 0.0 {
            (near_gain, far_gain)
        } else {
            (far_gain, near_gain)
        }
    }
}
