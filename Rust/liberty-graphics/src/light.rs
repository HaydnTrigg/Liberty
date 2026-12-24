use glam::{Vec3, Vec4};
use liberty_platform::LightType;

#[derive(Clone, Copy, PartialEq, Debug, Default)]
pub struct Light {
    pub r#type: LightType,
    pub diffuse: Vec4,
    pub specular: Vec4,
    pub ambient: Vec4,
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
