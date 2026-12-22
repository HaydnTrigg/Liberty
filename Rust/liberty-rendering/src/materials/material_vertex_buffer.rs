use liberty_graphics::PipelineVertexBuffer;

#[derive(Clone, PartialEq)]
pub struct MaterialVertexBuffer {
    pub handle: PipelineVertexBuffer,
    pub base_vertex: u32,
}

impl MaterialVertexBuffer {
    pub fn new(handle: PipelineVertexBuffer, base_vertex: u32) -> MaterialVertexBuffer {
        MaterialVertexBuffer {
            handle,
            base_vertex,
        }
    }
}

impl Default for MaterialVertexBuffer {
    fn default() -> Self {
        MaterialVertexBuffer {
            handle: PipelineVertexBuffer::none(),
            base_vertex: 0,
        }
    }
}
