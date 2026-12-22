use bytemuck::{Pod, Zeroable};

use crate::numerics::Vector4;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, Pod, Zeroable)]
pub(crate) struct LightConstants {
    pub position: Vector4,
    pub direction: Vector4,
    pub diffuse: Vector4,
    pub specular: Vector4,
    pub ambient: Vector4,
    pub attenuation: Vector4,
    pub spot: Vector4,
}
