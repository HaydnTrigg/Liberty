use bytemuck::{Pod, Zeroable};
use glam::Vec3;
use liberty_platform::VertexFormat;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Pod, Zeroable)]
pub(crate) struct ShadowVertex {
    pub position: Vec3,
    pub color: u32,
    pub u: f32,
    pub v: f32,
}

impl ShadowVertex {
    pub const FORMAT: VertexFormat =
        VertexFormat(VertexFormat::Xyz.0 | VertexFormat::Diffuse.0 | VertexFormat::Texture1.0);

    pub fn new(position: Vec3, color: u32, u: f32, v: f32) -> ShadowVertex {
        ShadowVertex {
            position,
            color,
            u,
            v,
        }
    }
}
