use crate::flight::FieldVertex;
use liberty_graphics::PipelineVertexBuffer;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;

pub struct AsteroidRendering;

impl AsteroidRendering {
    pub fn prepare_vertex_buffer(
        buffer: &mut PipelineVertexBuffer,
        vertices: Option<&[FieldVertex]>,
        count: i32,
    ) -> bool {
        if *buffer == PipelineVertexBuffer::none()
            && let Some(vertices) = vertices
        {
            *buffer = RenderHost::pipeline()
                .borrow_mut()
                .create_vertex_buffer(FieldVertex::FORMAT, &vertices[..count as usize]);
        }
        *buffer != PipelineVertexBuffer::none()
    }
    pub fn release(buffer: &mut PipelineVertexBuffer) {
        buffer.dispose();
        *buffer = PipelineVertexBuffer::none();
    }
    pub fn set_lit_states(translucent: bool) {
        let pipeline = RenderHost::pipeline();
        let mut pipeline = pipeline.borrow_mut();
        MaterialStates::lit(pipeline.states(), translucent);
        pipeline.states().alpha_reference = if translucent { 5 } else { 127 };
    }
}
