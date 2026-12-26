use bytemuck::{Pod, Zeroable};
use glam::{Vec2, Vec3};
use liberty_platform::VertexFormat;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Pod, Zeroable)]
pub(crate) struct FxVertex {
    pub position: Vec3,
    pub color: u32,
    pub uv: Vec2,
}

impl FxVertex {
    pub const FORMAT: VertexFormat =
        VertexFormat(VertexFormat::Xyz.0 | VertexFormat::Diffuse.0 | VertexFormat::Texture1.0);
}
