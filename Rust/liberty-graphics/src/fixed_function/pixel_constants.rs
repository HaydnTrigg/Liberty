use bytemuck::{Pod, Zeroable};

use crate::fixed_function::StageArray;
use crate::numerics::Vector4;

#[repr(C)]
#[derive(Clone, Copy, Debug, Pod, Zeroable)]
pub(crate) struct PixelConstants {
    pub stages: StageArray,
    pub texture_factor: Vector4,
    pub fog_color: Vector4,
    pub fog_parameters: Vector4,
    pub fog_enable: u32,
    pub fog_table_mode: u32,
    pub fog_vertex_mode: u32,
    pub range_fog: u32,
    pub alpha_test: u32,
    pub alpha_function: u32,
    pub alpha_reference: u32,
    pub specular_enable: u32,
    pub no_texture: Vector4,
    pub point_filters: [u32; 8],
}
