use liberty_platform::EaxEnvironment;

use crate::{Positional, Reverb, ReverbSettings};

#[derive(Clone, Copy, PartialEq, Debug)]
pub struct SoundManagerOptions {
    pub use_eax: bool,
    pub right_handed: bool,
    pub three_d_by_default: bool,
    pub max_channels: u32,
    pub never_set_start_position: bool,
    pub extra_debug_info: bool,
    pub max_pan: f32,
    pub reverb: ReverbSettings,
}

impl Default for SoundManagerOptions {
    fn default() -> SoundManagerOptions {
        SoundManagerOptions {
            use_eax: false,
            right_handed: false,
            three_d_by_default: true,
            max_channels: 0,
            never_set_start_position: false,
            extra_debug_info: false,
            max_pan: Positional::MAX_PAN_DECIBELS,
            reverb: ReverbSettings::new(EaxEnvironment::Generic, 0.0, Reverb::MIN_DECAY_TIME, 1.0),
        }
    }
}
