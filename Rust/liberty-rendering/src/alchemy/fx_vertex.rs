use bytemuck::{Pod, Zeroable};
use liberty_platform::VertexFormat;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Pod, Zeroable)]
pub(crate) struct FxVertex {
    pub x: f32,
    pub y: f32,
    pub z: f32,
    pub color: u32,
    pub u: f32,
    pub v: f32,
}

impl FxVertex {
    pub const FORMAT: VertexFormat =
        VertexFormat(VertexFormat::Xyz.0 | VertexFormat::Diffuse.0 | VertexFormat::Texture1.0);
}
