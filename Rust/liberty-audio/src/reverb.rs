use liberty_platform::EaxEnvironment;

use crate::interop::ReverbParameters;

#[derive(Clone, Copy, PartialEq, Debug)]
pub struct ReverbSettings {
    pub environment: EaxEnvironment,
    pub volume: f32,
    pub decay: f32,
    pub damping: f32,
}

impl ReverbSettings {
    pub(crate) const ENGINE_DEFAULT: ReverbSettings =
        ReverbSettings::new(EaxEnvironment::Generic, 0.0, 1.0, 1.0);

    pub const fn new(
        environment: EaxEnvironment,
        volume: f32,
        decay: f32,
        damping: f32,
    ) -> ReverbSettings {
        ReverbSettings {
            environment,
            volume,
            decay,
            damping,
        }
    }
}

pub(crate) struct Reverb;

#[derive(Clone, Copy)]
struct I3dl2Parameters {
    wet_dry_mix: f32,
    room: i32,
    room_high_frequency: i32,
    decay_time: f32,
    decay_high_frequency_ratio: f32,
    reflections: i32,
    reflections_delay: f32,
    reverb: i32,
    reverb_delay: f32,
    diffusion: f32,
    density: f32,
    high_frequency_reference: f32,
}

const fn preset(
    (room, room_high_frequency): (i32, i32),
    (decay_time, decay_high_frequency_ratio): (f32, f32),
    (reflections, reflections_delay): (i32, f32),
    (reverb, reverb_delay): (i32, f32),
    diffusion: f32,
    density: f32,
) -> I3dl2Parameters {
    I3dl2Parameters {
        wet_dry_mix: 100.0,
        room,
        room_high_frequency,
        decay_time,
        decay_high_frequency_ratio,
        reflections,
        reflections_delay,
        reverb,
        reverb_delay,
        diffusion,
        density,
        high_frequency_reference: 5000.0,
    }
}

static PRESETS: [I3dl2Parameters; 23] = [
    preset(
        (-1000, -100),
        (1.49, 0.83),
        (-2602, 0.007),
        (200, 0.011),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -6000),
        (0.17, 0.10),
        (-1204, 0.001),
        (207, 0.002),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -454),
        (0.40, 0.83),
        (-1646, 0.002),
        (53, 0.003),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -1200),
        (1.49, 0.54),
        (-370, 0.007),
        (1030, 0.011),
        100.0,
        60.0,
    ),
    preset(
        (-1000, -6000),
        (0.50, 0.10),
        (-1376, 0.003),
        (-1104, 0.004),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -300),
        (2.31, 0.64),
        (-711, 0.012),
        (83, 0.017),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -476),
        (4.32, 0.59),
        (-789, 0.020),
        (-289, 0.030),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -500),
        (3.92, 0.70),
        (-1230, 0.020),
        (-2, 0.029),
        100.0,
        100.0,
    ),
    preset(
        (-1000, 0),
        (2.91, 1.30),
        (-602, 0.015),
        (-302, 0.022),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -698),
        (7.24, 0.33),
        (-1166, 0.020),
        (16, 0.030),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -1000),
        (10.05, 0.23),
        (-602, 0.020),
        (198, 0.030),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -4000),
        (0.30, 0.10),
        (-1831, 0.002),
        (-1630, 0.030),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -300),
        (1.49, 0.59),
        (-1219, 0.007),
        (441, 0.011),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -237),
        (2.70, 0.79),
        (-1214, 0.013),
        (395, 0.020),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -270),
        (1.49, 0.86),
        (-1204, 0.007),
        (-4, 0.011),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -3300),
        (1.49, 0.54),
        (-2560, 0.162),
        (-613, 0.088),
        79.0,
        100.0,
    ),
    preset(
        (-1000, -800),
        (1.49, 0.67),
        (-2273, 0.007),
        (-2217, 0.011),
        50.0,
        100.0,
    ),
    preset(
        (-1000, -2500),
        (1.49, 0.21),
        (-2780, 0.300),
        (-2014, 0.100),
        27.0,
        100.0,
    ),
    preset(
        (-1000, -1000),
        (1.49, 0.83),
        (-10000, 0.061),
        (500, 0.025),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -2000),
        (1.49, 0.50),
        (-2466, 0.179),
        (-2514, 0.100),
        21.0,
        100.0,
    ),
    preset(
        (-1000, 0),
        (1.65, 1.50),
        (-1363, 0.008),
        (-1153, 0.012),
        100.0,
        100.0,
    ),
    preset(
        (-1000, -1000),
        (2.81, 0.14),
        (429, 0.014),
        (648, 0.021),
        80.0,
        60.0,
    ),
    preset(
        (-1000, -4000),
        (1.49, 0.10),
        (-449, 0.007),
        (1700, 0.011),
        100.0,
        100.0,
    ),
];

impl Reverb {
    pub const MIN_DECAY_TIME: f32 = 0.1;

    const MAX_DECAY_TIME: f32 = 20.0;

    const MIN_DAMPING: f32 = 0.1;

    pub const MAX_DAMPING: f32 = 2.0;

    const MILLIBELS_PER_DECIBEL: f32 = 100.0;

    pub fn parameters(
        environment: EaxEnvironment,
        decay_time: f32,
        damping: f32,
    ) -> ReverbParameters {
        let index = if (environment.0 as usize) < PRESETS.len() {
            environment.0 as usize
        } else {
            EaxEnvironment::Generic.0 as usize
        };
        let mut preset = PRESETS[index];
        preset.decay_time = decay_time.clamp(Reverb::MIN_DECAY_TIME, Reverb::MAX_DECAY_TIME);
        preset.decay_high_frequency_ratio = damping.clamp(Reverb::MIN_DAMPING, Reverb::MAX_DAMPING);
        let mut native = Reverb::convert(&preset);
        native.wet_dry_mix = 100.0;
        native
    }

    fn convert(preset: &I3dl2Parameters) -> ReverbParameters {
        const MAX_REFLECTIONS_DELAY: i32 = 300;
        const MAX_REVERB_DELAY: i32 = 85;
        const FLAT_EQ_GAIN: i32 = 8;
        let mut native = ReverbParameters {
            rear_delay: 5,
            side_delay: 5,
            position_left: 6,
            position_right: 6,
            position_matrix_left: 27,
            position_matrix_right: 27,
            room_size: 100.0,
            low_eq_cutoff: 4,
            high_eq_cutoff: 6,
            room_filter_main: preset.room as f32 / Reverb::MILLIBELS_PER_DECIBEL,
            room_filter_high_frequency: preset.room_high_frequency as f32
                / Reverb::MILLIBELS_PER_DECIBEL,
            ..ReverbParameters::default()
        };

        if preset.decay_high_frequency_ratio >= 1.0 {
            let index = ((-4.0 * (preset.decay_high_frequency_ratio as f64).log10()) as i32)
                .max(-FLAT_EQ_GAIN);
            native.low_eq_gain = (if index < 0 {
                index + FLAT_EQ_GAIN
            } else {
                FLAT_EQ_GAIN
            }) as u8;
            native.high_eq_gain = FLAT_EQ_GAIN as u8;
            native.decay_time = preset.decay_time * preset.decay_high_frequency_ratio;
        } else {
            let index = ((4.0 * (preset.decay_high_frequency_ratio as f64).log10()) as i32)
                .max(-FLAT_EQ_GAIN);
            native.low_eq_gain = FLAT_EQ_GAIN as u8;
            native.high_eq_gain = (if index < 0 {
                index + FLAT_EQ_GAIN
            } else {
                FLAT_EQ_GAIN
            }) as u8;
            native.decay_time = preset.decay_time;
        }

        let mut reflections_delay = preset.reflections_delay * 1000.0;
        if reflections_delay >= MAX_REFLECTIONS_DELAY as f32 {
            reflections_delay = (MAX_REFLECTIONS_DELAY - 1) as f32;
        } else if reflections_delay <= 1.0 {
            reflections_delay = 1.0;
        }
        native.reflections_delay = reflections_delay as u32;

        let mut reverb_delay = preset.reverb_delay * 1000.0;
        if reverb_delay >= MAX_REVERB_DELAY as f32 {
            reverb_delay = (MAX_REVERB_DELAY - 1) as f32;
        }
        native.reverb_delay = reverb_delay as u8;

        native.reflections_gain = preset.reflections as f32 / Reverb::MILLIBELS_PER_DECIBEL;
        native.reverb_gain = preset.reverb as f32 / Reverb::MILLIBELS_PER_DECIBEL;
        native.early_diffusion = (15.0 * preset.diffusion / 100.0) as u8;
        native.late_diffusion = native.early_diffusion;
        native.density = preset.density;
        native.room_filter_frequency = preset.high_frequency_reference;
        native.wet_dry_mix = preset.wet_dry_mix;
        native.disable_late_field = 0;
        native
    }
}
