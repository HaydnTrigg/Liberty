use liberty_graphics::PipelineIndexBuffer;

#[derive(Clone, PartialEq)]
pub struct MaterialIndexBuffer {
    pub handle: PipelineIndexBuffer,
    pub base_index: u32,
}

impl MaterialIndexBuffer {
    pub fn new(handle: PipelineIndexBuffer, base_index: u32) -> MaterialIndexBuffer {
        MaterialIndexBuffer { handle, base_index }
    }
}

impl Default for MaterialIndexBuffer {
    fn default() -> Self {
        MaterialIndexBuffer {
            handle: PipelineIndexBuffer::none(),
            base_index: 0,
        }
    }
}
