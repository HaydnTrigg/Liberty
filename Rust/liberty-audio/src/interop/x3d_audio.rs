/* Derived from F3DAudio.c in FAudio - XAudio Reimplementation for FNA, translated to Rust and reduced to the
 * calculations Liberty uses (altered source).
 *
 * Copyright (c) 2011-2024 Ethan Lee, Luigi Auriemma, and the MonoGame Team
 *
 * This software is provided 'as-is', without any express or implied warranty.
 * In no event will the authors be held liable for any damages arising from
 * the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 * claim that you wrote the original software. If you use this software in a
 * product, an acknowledgment in the product documentation would be
 * appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not be
 * misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source distribution.
 *
 * Ethan "flibitijibibo" Lee <flibitijibibo@flibitijibibo.com>
 */

use std::cmp::Ordering;
use std::f32::consts::{FRAC_1_SQRT_2, PI};

use liberty_platform::interop::HResult;

use crate::{SourcePcm, Vector3};

const TWO_PI: f32 = 2.0 * PI;
const FLAT_CURVE: [CurvePoint; 2] = [
    CurvePoint {
        distance: 0.0,
        dsp_setting: 1.0,
    },
    CurvePoint {
        distance: 1.0,
        dsp_setting: 1.0,
    },
];
const REVERB_CURVE: [CurvePoint; 2] = [
    CurvePoint {
        distance: 0.0,
        dsp_setting: 1.0,
    },
    CurvePoint {
        distance: 1.0,
        dsp_setting: 0.0,
    },
];
const DIFFUSION_LERP_MIDPOINT_VALUE: f32 = FRAC_1_SQRT_2;
const DIFFUSION_DISTANCE_MINIMUM_INNER_RADIUS: f32 = 4e-7;
const DIFFUSION_DISTANCE_EQUAL_ENERGY: f32 = 1e-7;

#[derive(Clone, Copy)]
struct CurvePoint {
    distance: f32,
    dsp_setting: f32,
}

#[derive(Clone, Copy)]
struct Speaker {
    azimuth: f32,
    matrix_index: usize,
}

#[derive(Clone, Default)]
pub(crate) struct X3DAudioHandle {
    speaker_mask: u32,
    speakers: Vec<Speaker>,
    speed_of_sound: f32,
    speed_of_sound_epsilon: f32,
}

#[derive(Clone, Copy, Default)]
pub(crate) struct Listener {
    pub orient_front: Vector3,
    pub orient_top: Vector3,
    pub position: Vector3,
    pub velocity: Vector3,
}

#[derive(Clone, Copy, Default)]
pub(crate) struct EmitterSettings {
    pub channel_count: u32,
    pub position: Vector3,
    pub velocity: Vector3,
    pub curve_distance_scaler: f32,
    pub doppler_scaler: f32,
}

pub(crate) struct DspOutput {
    pub doppler_factor: f32,
    pub reverb_level: f32,
}

pub(crate) struct X3DAudio;

fn lerp(alpha: f32, x: f32, y: f32) -> f32 {
    (1.0 - alpha) * x + alpha * y
}

fn speaker_azimuth(bit: u32, stereo: bool) -> Option<f32> {
    match bit {
        X3DAudio::SPEAKER_FRONT_LEFT => Some(if stereo {
            PI * 3.0 / 2.0
        } else {
            PI * 7.0 / 4.0
        }),
        X3DAudio::SPEAKER_FRONT_RIGHT => Some(if stereo {
            PI * 1.0 / 2.0
        } else {
            PI * 1.0 / 4.0
        }),
        X3DAudio::SPEAKER_FRONT_CENTER => Some(0.0),
        X3DAudio::SPEAKER_BACK_LEFT => Some(PI * 5.0 / 4.0),
        X3DAudio::SPEAKER_BACK_RIGHT => Some(PI * 3.0 / 4.0),
        X3DAudio::SPEAKER_FRONT_LEFT_OF_CENTER => Some(PI * 15.0 / 8.0),
        X3DAudio::SPEAKER_FRONT_RIGHT_OF_CENTER => Some(PI * 1.0 / 8.0),
        X3DAudio::SPEAKER_BACK_CENTER => Some(PI),
        X3DAudio::SPEAKER_SIDE_LEFT => Some(PI * 3.0 / 2.0),
        X3DAudio::SPEAKER_SIDE_RIGHT => Some(PI * 1.0 / 2.0),
        _ => None,
    }
}

fn distance_attenuation(normalized_distance: f32, points: &[CurvePoint]) -> f32 {
    let mut index = 1;
    while index < points.len() && normalized_distance >= points[index].distance {
        index += 1;
    }
    if index == points.len() {
        return points[points.len() - 1].dsp_setting;
    }
    let alpha = (points[index].distance - normalized_distance)
        / (points[index].distance - points[index - 1].distance);
    lerp(
        alpha,
        points[index].dsp_setting,
        points[index - 1].dsp_setting,
    )
}

fn find_speakers(speakers: &[Speaker], emitter_azimuth: f32) -> (Speaker, Speaker) {
    let count = speakers.len();
    let mut index = 0;
    let mut next = 0;
    while index < count {
        let a0 = speakers[index].azimuth;
        next = (index + 1) % count;
        let a1 = speakers[next].azimuth;
        if a0 < a1 {
            if emitter_azimuth >= a0 && emitter_azimuth < a1 {
                break;
            }
        } else if emitter_azimuth >= a0 || emitter_azimuth < a1 {
            break;
        }
        index += 1;
    }
    if index == count {
        index = count - 1;
        next = 0;
    }
    (speakers[index], speakers[next])
}

fn diffusion_factors(radial_distance: f32) -> (f32, f32, f32) {
    let normalized = radial_distance / DIFFUSION_DISTANCE_MINIMUM_INNER_RADIUS;
    if radial_distance <= DIFFUSION_DISTANCE_EQUAL_ENERGY {
        (1.0, 0.0, 0.0)
    } else if normalized <= 0.5 {
        let all = 1.0 - 2.0 * normalized;
        let matching = lerp(2.0 * normalized, 0.0, DIFFUSION_LERP_MIDPOINT_VALUE);
        (all, matching, 1.0 - all - matching)
    } else if normalized <= 1.0 {
        let matching = lerp(2.0 * (normalized - 0.5), DIFFUSION_LERP_MIDPOINT_VALUE, 1.0);
        (0.0, matching, 1.0 - matching)
    } else {
        (0.0, 1.0, 0.0)
    }
}

fn pan_pair(
    speakers: &[Speaker],
    mut azimuth: f32,
    energy: f32,
    channel: usize,
    source_channels: usize,
    matrix: &mut [f32],
) {
    let (first, second) = find_speakers(speakers, azimuth);
    let mut a0 = first.azimuth;
    let a1 = second.azimuth;
    if a0 > a1 {
        if azimuth >= a0 {
            azimuth -= TWO_PI;
        }
        a0 -= TWO_PI;
    }
    let value = if a1 != a0 {
        (azimuth - a0) / (a1 - a0)
    } else {
        0.0
    };
    matrix[first.matrix_index * source_channels + channel] += (1.0 - value) * energy;
    matrix[second.matrix_index * source_channels + channel] += value * energy;
}

fn channel_coefficients(
    speakers: &[Speaker],
    listener: &Listener,
    channel_position: Vector3,
    attenuation: f32,
    channel: usize,
    source_channels: usize,
    matrix: &mut [f32],
) {
    let right = Vector3::cross(listener.orient_top, listener.orient_front);
    let elevation = Vector3::dot(listener.orient_top, channel_position);
    let plane = channel_position - listener.orient_top * elevation;
    let radial_distance = Vector3::dot(plane, plane).sqrt();
    let (all, matching, opposite) = diffusion_factors(radial_distance);

    if all > 0.0 {
        let energy = all * attenuation / speakers.len() as f32;
        for speaker in speakers {
            matrix[speaker.matrix_index * source_channels + channel] += energy;
        }
    }
    let x = Vector3::dot(listener.orient_front, plane);
    let y = Vector3::dot(right, plane);
    if matching > 0.0 {
        let mut azimuth = y.atan2(x);
        if azimuth < 0.0 {
            azimuth += TWO_PI;
        }
        pan_pair(
            speakers,
            azimuth,
            matching * attenuation,
            channel,
            source_channels,
            matrix,
        );
    }
    if opposite > 0.0 {
        let mut azimuth = y.atan2(x) + PI;
        if azimuth < 0.0 {
            azimuth += TWO_PI;
        } else if azimuth > TWO_PI {
            azimuth -= TWO_PI;
        }
        pan_pair(
            speakers,
            azimuth,
            opposite * attenuation,
            channel,
            source_channels,
            matrix,
        );
    }
}

impl X3DAudio {
    pub const CALCULATE_MATRIX: u32 = 0x00000001;
    pub const CALCULATE_REVERB: u32 = 0x00000010;
    pub const CALCULATE_DOPPLER: u32 = 0x00000020;

    pub const SPEAKER_FRONT_LEFT: u32 = 0x1;
    pub const SPEAKER_FRONT_RIGHT: u32 = 0x2;
    pub const SPEAKER_FRONT_CENTER: u32 = 0x4;
    pub const SPEAKER_LOW_FREQUENCY: u32 = 0x8;
    pub const SPEAKER_BACK_LEFT: u32 = 0x10;
    pub const SPEAKER_BACK_RIGHT: u32 = 0x20;
    pub const SPEAKER_FRONT_LEFT_OF_CENTER: u32 = 0x40;
    pub const SPEAKER_FRONT_RIGHT_OF_CENTER: u32 = 0x80;
    pub const SPEAKER_BACK_CENTER: u32 = 0x100;
    pub const SPEAKER_SIDE_LEFT: u32 = 0x200;
    pub const SPEAKER_SIDE_RIGHT: u32 = 0x400;

    pub fn initialize(
        speaker_channel_mask: u32,
        speed_of_sound: f32,
        instance: &mut X3DAudioHandle,
    ) -> i32 {
        if speaker_channel_mask == 0
            || speed_of_sound
                .partial_cmp(&f32::MIN_POSITIVE)
                .is_none_or(Ordering::is_lt)
        {
            return HResult::FAIL;
        }
        let stereo_layout = speaker_channel_mask & !X3DAudio::SPEAKER_LOW_FREQUENCY
            == X3DAudio::SPEAKER_FRONT_LEFT | X3DAudio::SPEAKER_FRONT_RIGHT;
        let mut speakers = Vec::new();
        let mut index = 0;
        for bit in 0..32 {
            let flag = 1u32 << bit;
            if speaker_channel_mask & flag == 0 {
                continue;
            }
            if let Some(azimuth) = speaker_azimuth(flag, stereo_layout) {
                speakers.push(Speaker {
                    azimuth,
                    matrix_index: index,
                });
            }
            index += 1;
        }
        speakers.sort_by(|left, right| left.azimuth.total_cmp(&right.azimuth));
        *instance = X3DAudioHandle {
            speaker_mask: speaker_channel_mask,
            speakers,
            speed_of_sound,
            speed_of_sound_epsilon: f32::from_bits(speed_of_sound.to_bits() - 1),
        };
        HResult::OK
    }

    pub fn calculate(
        instance: &X3DAudioHandle,
        listener: &Listener,
        emitter: &EmitterSettings,
        flags: u32,
        matrix: &mut [f32],
        destination_channels: u32,
    ) -> DspOutput {
        if instance.speaker_mask == 0
            || emitter.channel_count < 1
            || emitter.channel_count > SourcePcm::MAX_CHANNELS as u32
            || (matrix.len() as u32) < emitter.channel_count * destination_channels
        {
            panic!("an instance, 1 or 2 channels and a matrix for them");
        }
        let source_channels = emitter.channel_count as usize;
        let emitter_to_listener = listener.position - emitter.position;
        let distance = Vector3::dot(emitter_to_listener, emitter_to_listener).sqrt();
        let normalized_distance = distance / emitter.curve_distance_scaler;

        if flags & X3DAudio::CALCULATE_MATRIX != 0 {
            let attenuation = distance_attenuation(normalized_distance, &FLAT_CURVE);
            let count = source_channels * destination_channels as usize;
            matrix[..count].fill(0.0);
            if destination_channels == 1 {
                matrix[..source_channels].fill(attenuation);
            } else if instance.speakers.len() == 1 {
                let speaker = instance.speakers[0].matrix_index;
                for channel in 0..source_channels {
                    matrix[speaker * source_channels + channel] = attenuation;
                }
            } else if !instance.speakers.is_empty() {
                let listener_to_emitter = emitter_to_listener * -1.0;
                for channel in 0..source_channels {
                    channel_coefficients(
                        &instance.speakers,
                        listener,
                        listener_to_emitter,
                        attenuation,
                        channel,
                        source_channels,
                        matrix,
                    );
                }
            }
        }

        let reverb_level = if flags & X3DAudio::CALCULATE_REVERB != 0 {
            distance_attenuation(normalized_distance, &REVERB_CURVE)
        } else {
            0.0
        };

        let mut doppler_factor = 1.0;
        if flags & X3DAudio::CALCULATE_DOPPLER != 0
            && distance > f32::EPSILON
            && emitter.doppler_scaler > 0.0
        {
            let listener_component =
                Vector3::dot(emitter_to_listener, listener.velocity) / distance;
            let emitter_component = Vector3::dot(emitter_to_listener, emitter.velocity) / distance;
            let epsilon = instance.speed_of_sound_epsilon;
            let scaled_listener =
                (listener_component * emitter.doppler_scaler).clamp(-epsilon, epsilon);
            let scaled_emitter =
                (emitter_component * emitter.doppler_scaler).clamp(-epsilon, epsilon);
            doppler_factor = ((instance.speed_of_sound - scaled_listener)
                / (instance.speed_of_sound - scaled_emitter))
                .clamp(0.5, 4.0);
        }
        DspOutput {
            doppler_factor,
            reverb_level,
        }
    }
}
