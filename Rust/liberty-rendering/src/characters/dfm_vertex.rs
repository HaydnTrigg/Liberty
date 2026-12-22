use bytemuck::{Pod, Zeroable};
use liberty_engine::mathematics::Vector;
use liberty_platform::VertexFormat;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Pod, Zeroable)]
pub struct DfmVertex {
    pub position: Vector,

    pub normal: Vector,

    pub u: f32,

    pub v: f32,
}

impl DfmVertex {
    pub const FORMAT: VertexFormat =
        VertexFormat(VertexFormat::Xyz.0 | VertexFormat::Normal.0 | VertexFormat::Texture1.0);
}
