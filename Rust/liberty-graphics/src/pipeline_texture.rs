use std::cell::{Ref, RefCell};
use std::hash::{Hash, Hasher};
use std::rc::{Rc, Weak};

use crate::resources::Texture;
use crate::{PixelFormat, PixelRectangle, RenderPipeline};

struct PipelineTextureData {
    pipeline: Option<Weak<RefCell<RenderPipeline>>>,
    id: u32,
    resource: RefCell<Option<Texture>>,
}

#[derive(Clone)]
pub struct PipelineTexture(Rc<PipelineTextureData>);

thread_local! {
    static NONE: PipelineTexture = PipelineTexture::new(None, 0, None);
}

impl PipelineTexture {
    pub fn none() -> PipelineTexture {
        NONE.with(|none| none.clone())
    }

    pub(crate) fn new(
        pipeline: Option<Weak<RefCell<RenderPipeline>>>,
        id: u32,
        resource: Option<Texture>,
    ) -> PipelineTexture {
        PipelineTexture(Rc::new(PipelineTextureData {
            pipeline,
            id,
            resource: RefCell::new(resource),
        }))
    }

    pub fn id(&self) -> u32 {
        self.0.id
    }

    pub(crate) fn resource(&self) -> Ref<'_, Option<Texture>> {
        self.0.resource.borrow()
    }

    pub(crate) fn take_resource(&self) -> Option<Texture> {
        self.0.resource.borrow_mut().take()
    }

    pub fn is_live(&self) -> bool {
        self.0.resource.borrow().is_some()
    }

    pub fn format(&self) -> PixelFormat {
        self.0
            .resource
            .borrow()
            .as_ref()
            .map_or(PixelFormat::Unknown, |resource| resource.format())
    }

    pub fn width(&self) -> u32 {
        self.0
            .resource
            .borrow()
            .as_ref()
            .map_or(0, |resource| resource.width()) as u32
    }

    pub fn height(&self) -> u32 {
        self.0
            .resource
            .borrow()
            .as_ref()
            .map_or(0, |resource| resource.height()) as u32
    }

    pub fn upload(&self, area: PixelRectangle, pixels: &[u8], pitch: i32) -> bool {
        self.0
            .resource
            .borrow()
            .as_ref()
            .is_some_and(|resource| resource.upload_area(0, area, pixels, pitch))
    }

    pub fn dispose(&self) {
        if let Some(pipeline) = self.0.pipeline.as_ref().and_then(Weak::upgrade) {
            pipeline.borrow_mut().destroy_texture(self);
        }
    }
}

impl PartialEq for PipelineTexture {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.0, &other.0)
    }
}

impl Eq for PipelineTexture {}

impl Hash for PipelineTexture {
    fn hash<H: Hasher>(&self, state: &mut H) {
        (Rc::as_ptr(&self.0) as usize).hash(state);
    }
}

impl std::fmt::Debug for PipelineTexture {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        write!(formatter, "PipelineTexture({})", self.0.id)
    }
}
