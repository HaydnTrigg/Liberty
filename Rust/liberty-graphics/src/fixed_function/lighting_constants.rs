use bytemuck::{Pod, Zeroable};

use crate::fixed_function::LightArray;
use crate::numerics::Vector4;

#[repr(C)]
#[derive(Clone, Copy, Debug, Pod, Zeroable)]
pub(crate) struct LightingConstants {
    pub lights: LightArray,
    pub material_diffuse: Vector4,
    pub material_ambient: Vector4,
    pub material_specular: Vector4,
    pub material_emissive: Vector4,
    pub global_ambient: Vector4,
    pub material_power: f32,
    pub light_count: u32,
    pub flags: u32,
    pub material_sources: u32,
}

impl LightingConstants {
    pub const LIGHTING_ENABLE: u32 = 1;

    pub const SPECULAR: u32 = 2;

    pub const LOCAL_VIEWER: u32 = 4;

    pub const NORMALIZE_NORMALS: u32 = 8;

    pub const COLOR_VERTEX: u32 = 16;
}
