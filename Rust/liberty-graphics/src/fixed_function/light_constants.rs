use bytemuck::{Pod, Zeroable};
use glam::Vec4;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, Pod, Zeroable)]
pub(crate) struct LightConstants {
    pub position: Vec4,
    pub direction: Vec4,
    pub diffuse: Vec4,
    pub specular: Vec4,
    pub ambient: Vec4,
    pub attenuation: Vec4,
    pub spot: Vec4,
}
