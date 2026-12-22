use liberty_engine::mathematics::Vector;

use crate::{D3DLight, LightRgb};

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct ThornLightProperties {
    pub color: LightRgb,
    pub direction: Vector,
    pub range: f32,
    pub cutoff: f32,
    pub is_on: bool,
    pub infinite: bool,
    pub d3d_light: D3DLight,
}
