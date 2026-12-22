use liberty_platform::LightType;

use crate::numerics::{Vector3, Vector4};

#[derive(Clone, Copy, PartialEq, Debug, Default)]
pub struct Light {
    pub r#type: LightType,
    pub diffuse: Vector4,
    pub specular: Vector4,
    pub ambient: Vector4,
    pub position: Vector3,
    pub direction: Vector3,
    pub range: f32,
    pub falloff: f32,
    pub constant_attenuation: f32,
    pub linear_attenuation: f32,
    pub quadratic_attenuation: f32,
    pub theta: f32,
    pub phi: f32,
}
