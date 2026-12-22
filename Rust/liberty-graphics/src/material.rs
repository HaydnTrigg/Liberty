use crate::numerics::Vector4;

#[derive(Clone, Copy, PartialEq, Debug, Default)]
pub struct Material {
    pub diffuse: Vector4,
    pub ambient: Vector4,
    pub specular: Vector4,
    pub emissive: Vector4,
    pub power: f32,
}
