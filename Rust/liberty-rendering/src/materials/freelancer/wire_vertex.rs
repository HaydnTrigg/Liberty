use bytemuck::{Pod, Zeroable};
use liberty_engine::mathematics::Vector;
use liberty_platform::VertexFormat;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Pod, Zeroable)]
pub(crate) struct WireVertex {
    pub position: Vector,
    pub color: u32,
}

impl WireVertex {
    pub const FORMAT: VertexFormat = VertexFormat(VertexFormat::Xyz.0 | VertexFormat::Diffuse.0);

    pub fn new(position: Vector, color: u32) -> WireVertex {
        WireVertex { position, color }
    }
}
