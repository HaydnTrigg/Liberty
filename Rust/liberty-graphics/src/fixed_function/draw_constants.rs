use bytemuck::{Pod, Zeroable};

use crate::fixed_function::TextureSizeArray;
use crate::numerics::Vector4;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Pod, Zeroable)]
pub(crate) struct DrawConstants {
    pub texture_sizes: TextureSizeArray,
    pub screen: Vector4,
    pub depth_range: Vector4,
    pub vertex_format: u32,
    pub fog_from_w: u32,
    pub padding: [u32; 2],
}
