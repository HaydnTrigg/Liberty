use bytemuck::{Pod, Zeroable};
use liberty_engine::mathematics::Vector;
use liberty_platform::VertexFormat;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Pod, Zeroable)]
pub(crate) struct ShadowVertex {
    pub position: Vector,
    pub color: u32,
    pub u: f32,
    pub v: f32,
}

impl ShadowVertex {
    pub const FORMAT: VertexFormat =
        VertexFormat(VertexFormat::Xyz.0 | VertexFormat::Diffuse.0 | VertexFormat::Texture1.0);

    pub fn new(position: Vector, color: u32, u: f32, v: f32) -> ShadowVertex {
        ShadowVertex {
            position,
            color,
            u,
            v,
        }
    }
}
