use std::any::Any;
use std::rc::Rc;

use liberty_platform::PrimitiveType;

use super::DeformablePart;
use crate::materials::{DrawOptions, MaterialContext, MaterialRef, UVBoneContext};

#[derive(Clone)]
pub struct DfmFaceGroup {
    pub material: Option<MaterialRef>,

    pub min_vertex: i32,

    pub max_vertex: i32,

    pub indices: Vec<u16>,

    pub uv_bone: i32,
}

impl DfmFaceGroup {
    pub fn new() -> DfmFaceGroup {
        DfmFaceGroup {
            material: None,
            min_vertex: 0,
            max_vertex: 0,
            indices: Vec::new(),
            uv_bone: -1,
        }
    }

    pub(crate) fn render(
        &self,
        part: &DeformablePart,
        context: &mut MaterialContext,
        start_index: i32,
        uv_context: Option<&Rc<UVBoneContext>>,
    ) {
        if let Some(material) = &self.material
            && !self.indices.is_empty()
        {
            context.component_context =
                uv_context.map(|uv_context| uv_context.clone() as Rc<dyn Any>);
            context.vertex_buffer = Some(part.vertex_buffer());
            context.index_buffer = Some(part.index_buffer());
            material.submit(
                context,
                PrimitiveType::TriangleList,
                self.min_vertex,
                self.max_vertex - self.min_vertex + 1,
                start_index,
                self.indices.len() as i32,
                DrawOptions {
                    prebound: true,
                    ..DrawOptions::default()
                },
            );
        }
    }
}

impl Default for DfmFaceGroup {
    fn default() -> Self {
        DfmFaceGroup::new()
    }
}
