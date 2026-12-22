use liberty_platform::FogMode;

use crate::LightRgb;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct ThornFogProperties {
    pub fog_on: bool,
    pub fog_table: bool,
    pub fog_color: LightRgb,
    pub fog_mode: FogMode,
    pub fog_start: f32,
    pub fog_end: f32,
    pub fog_density: f32,
}
