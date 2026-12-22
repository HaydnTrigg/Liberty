use std::any::Any;
use std::rc::Rc;

use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::{Transform, Vector};
use liberty_engine::scene::EngineInstanceRef;
use liberty_graphics::RenderPipelineRef;

use crate::materials::{DrawOptions, MaterialRef};
use crate::meshes::{IMesh, RenderOptions};

pub type MeshPartRef = Rc<dyn MeshPart>;

pub trait MeshPart: Any {
    fn centroid(&self) -> Vector;

    fn get_bounding_box(&self, r#box: &mut [f32]);

    fn hook_up(&self);

    #[doc(hidden)]
    fn destroy(&self) {}

    #[doc(hidden)]
    fn create_instance(self: Rc<Self>, instance: &EngineInstanceRef);

    #[doc(hidden)]
    fn destroy_instance(&self, _instance: &EngineInstanceRef) {}

    #[doc(hidden)]
    fn select(self: Rc<Self>, _instance: &EngineInstanceRef) -> bool {
        true
    }

    #[doc(hidden)]
    fn hook_up_instance(&self, _instance: &EngineInstanceRef) {
        self.hook_up();
    }

    fn as_mesh(self: Rc<Self>) -> Option<Rc<dyn IMesh>> {
        None
    }

    #[doc(hidden)]
    fn instance_mesh(self: Rc<Self>, _instance: &EngineInstanceRef) -> Option<Rc<dyn IMesh>> {
        self.as_mesh()
    }

    #[doc(hidden)]
    fn render(
        &self,
        pipeline: &RenderPipelineRef,
        camera: &dyn IRenderCamera,
        instance: &EngineInstanceRef,
        options: RenderOptions,
        modifier: Option<Transform>,
        material: Option<&MaterialRef>,
    );
}

impl dyn MeshPart {
    pub fn is<T: MeshPart>(&self) -> bool {
        (self as &dyn Any).is::<T>()
    }

    pub fn downcast_ref<T: MeshPart>(&self) -> Option<&T> {
        (self as &dyn Any).downcast_ref::<T>()
    }

    pub fn downcast_rc<T: MeshPart>(self: &Rc<Self>) -> Option<Rc<T>> {
        let any: Rc<dyn Any> = self.clone();
        any.downcast::<T>().ok()
    }

    pub(crate) fn sorted_draw(options: RenderOptions) -> DrawOptions {
        DrawOptions {
            sorted: true,
            no_vertex_buffer: options.no_vertex_buffer,
            ..DrawOptions::default()
        }
    }
}
