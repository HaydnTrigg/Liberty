use bytemuck::{Pod, Zeroable};

use crate::fixed_function::StageArray;
use glam::Vec4;

#[repr(C)]
#[derive(Clone, Copy, Debug, Pod, Zeroable)]
pub(crate) struct PixelConstants {
    pub stages: StageArray,
    pub texture_factor: Vec4,
    pub fog_color: Vec4,
    pub fog_parameters: Vec4,
    pub fog_enable: u32,
    pub fog_table_mode: u32,
    pub fog_vertex_mode: u32,
    pub range_fog: u32,
    pub alpha_test: u32,
    pub alpha_function: u32,
    pub alpha_reference: u32,
    pub specular_enable: u32,
    pub no_texture: Vec4,
    pub point_filters: [u32; 8],
}
