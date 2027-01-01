use bytemuck::{Pod, Zeroable};

use crate::fixed_function::TextureSizeArray;
use glam::Vec4;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Pod, Zeroable)]
pub(crate) struct DrawConstants {
    pub texture_sizes: TextureSizeArray,
    pub screen: Vec4,
    pub depth_range: Vec4,
    pub clip: Vec4,
    pub vertex_format: u32,
    pub fog_from_w: u32,
    pub padding: [u32; 2],
}
