use std::cell::{Ref, RefCell};
use std::hash::{Hash, Hasher};
use std::rc::{Rc, Weak};

use bytemuck::Pod;

use crate::RenderPipeline;
use crate::resources::GeometryBuffer;

struct PipelineVertexBufferData {
    pipeline: Option<Weak<RefCell<RenderPipeline>>>,
    id: u32,
    resource: RefCell<Option<GeometryBuffer>>,
}

#[derive(Clone)]
pub struct PipelineVertexBuffer(Rc<PipelineVertexBufferData>);

thread_local! {
    static NONE: PipelineVertexBuffer = PipelineVertexBuffer::new(None, 0, None);
}

impl PipelineVertexBuffer {
    pub fn none() -> PipelineVertexBuffer {
        NONE.with(|none| none.clone())
    }

    pub(crate) fn new(
        pipeline: Option<Weak<RefCell<RenderPipeline>>>,
        id: u32,
        resource: Option<GeometryBuffer>,
    ) -> PipelineVertexBuffer {
        PipelineVertexBuffer(Rc::new(PipelineVertexBufferData {
            pipeline,
            id,
            resource: RefCell::new(resource),
        }))
    }

    pub fn id(&self) -> u32 {
        self.0.id
    }

    pub(crate) fn resource(&self) -> Ref<'_, Option<GeometryBuffer>> {
        self.0.resource.borrow()
    }

    pub(crate) fn take_resource(&self) -> Option<GeometryBuffer> {
        self.0.resource.borrow_mut().take()
    }

    pub fn update<T: Pod>(&self, vertices: &[T]) {
        if self.0.pipeline.as_ref().and_then(Weak::upgrade).is_some()
            && let Some(resource) = self.0.resource.borrow_mut().as_mut()
        {
            resource.update(bytemuck::cast_slice(vertices));
        }
    }

    pub fn dispose(&self) {
        if let Some(pipeline) = self.0.pipeline.as_ref().and_then(Weak::upgrade) {
            pipeline.borrow_mut().destroy_vertex_buffer(self);
        }
    }
}

impl PartialEq for PipelineVertexBuffer {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.0, &other.0)
    }
}

impl Eq for PipelineVertexBuffer {}

impl Hash for PipelineVertexBuffer {
    fn hash<H: Hasher>(&self, state: &mut H) {
        (Rc::as_ptr(&self.0) as usize).hash(state);
    }
}

impl std::fmt::Debug for PipelineVertexBuffer {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        write!(formatter, "PipelineVertexBuffer({})", self.0.id)
    }
}
