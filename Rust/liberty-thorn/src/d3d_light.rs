use liberty_platform::LightType;

use crate::D3DColorValue;
use glam::Vec3;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct D3DLight {
    pub r#type: LightType,
    pub diffuse: D3DColorValue,
    pub specular: D3DColorValue,
    pub ambient: D3DColorValue,
    pub position: Vec3,
    pub direction: Vec3,
    pub range: f32,
    pub falloff: f32,
    pub constant_attenuation: f32,
    pub linear_attenuation: f32,
    pub quadratic_attenuation: f32,
    pub theta: f32,
    pub phi: f32,
}
