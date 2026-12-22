use bytemuck::{Pod, Zeroable};

use crate::numerics::Matrix4x4;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, Pod, Zeroable)]
pub(crate) struct StageConstants {
    pub color_operation: u32,
    pub color_argument1: u32,
    pub color_argument2: u32,
    pub color_argument0: u32,
    pub alpha_operation: u32,
    pub alpha_argument1: u32,
    pub alpha_argument2: u32,
    pub alpha_argument0: u32,
    pub result_argument: u32,
    pub coordinate_index: u32,
    pub transform_flags: u32,
    pub texture_kind: u32,
    pub transform: Matrix4x4,
}

impl StageConstants {
    pub const TEXTURE_2D: u32 = 1;

    pub const TEXTURE_CUBE: u32 = 2;
}
