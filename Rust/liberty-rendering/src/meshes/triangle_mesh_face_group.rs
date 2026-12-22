use std::cell::{Cell, RefCell};

use liberty_engine::meshes::TriangleMeshFaceGroupData;
use liberty_platform::PrimitiveType;

use crate::materials::{IndexMemory, MaterialRef};
use crate::meshes::face_group_pass::FaceGroupPass;

pub(crate) struct TriangleMeshFaceGroup {
    data: TriangleMeshFaceGroupData,
    face_indices: IndexMemory,
    pub material: RefCell<Option<MaterialRef>>,
    pub render_order: Cell<FaceGroupPass>,
}

impl TriangleMeshFaceGroup {
    pub fn new(data: TriangleMeshFaceGroupData) -> TriangleMeshFaceGroup {
        let face_indices = IndexMemory::from_slice(data.face_indices.as_deref().unwrap_or(&[]));
        TriangleMeshFaceGroup {
            data,
            face_indices,
            material: RefCell::new(None),
            render_order: Cell::new(FaceGroupPass::NoMaterial),
        }
    }

    pub fn data(&self) -> &TriangleMeshFaceGroupData {
        &self.data
    }

    pub fn primitive_type(&self) -> PrimitiveType {
        if self.data.strip {
            PrimitiveType::TriangleStrip
        } else {
            PrimitiveType::TriangleList
        }
    }

    pub fn face_indices(&self) -> &IndexMemory {
        &self.face_indices
    }
}
