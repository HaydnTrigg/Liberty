use std::rc::Rc;

use liberty_engine::meshes::{VMeshData, VWireData};
use liberty_graphics::RenderPipelineRef;
use liberty_platform::PrimitiveType;

use crate::meshes::{VMeshEntry, VMeshLibrary};

pub struct VMeshWireframe {
    pipeline: RenderPipelineRef,
    library: Rc<VMeshLibrary>,
    data: VWireData,
}

impl VMeshWireframe {
    pub(crate) fn new(
        pipeline: &RenderPipelineRef,
        library: &Rc<VMeshLibrary>,
        data: VWireData,
    ) -> VMeshWireframe {
        VMeshWireframe {
            pipeline: pipeline.clone(),
            library: library.clone(),
            data,
        }
    }

    pub fn data(&self) -> &VWireData {
        &self.data
    }

    pub fn mesh(&self) -> Option<Rc<VMeshEntry>> {
        self.library.find(self.data.mesh_crc())
    }

    pub fn with_mesh_data<R>(&self, read: impl FnOnce(Option<&VMeshData>) -> R) -> R {
        let mesh = self.mesh();
        read(mesh.as_ref().map(|mesh| mesh.data()))
    }

    pub fn draw(&self) {
        let Some(mesh) = self.library.find(self.data.mesh_crc()) else {
            return;
        };
        let Some(group) = mesh.group() else {
            return;
        };
        if !group.prepare_vertex_buffer() {
            return;
        }
        let vertex_buffer = mesh.vertex_buffer();
        let indices = self.data.indices();
        self.pipeline.borrow_mut().draw_indexed_vertex_buffer(
            PrimitiveType::LineList,
            &vertex_buffer.handle,
            vertex_buffer
                .base_vertex
                .wrapping_add(self.data.start_vertex() as u32),
            self.data.vertex_count() as u32,
            indices,
            indices.len() as u32,
        );
    }
}
