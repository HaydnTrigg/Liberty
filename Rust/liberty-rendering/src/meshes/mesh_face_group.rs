use liberty_platform::PrimitiveType;

use crate::materials::{MaterialRef, MeshEdges};

#[derive(Clone)]
pub struct MeshFaceGroup {
    pub primitive_type: PrimitiveType,
    pub material: Option<MaterialRef>,
    pub edges: MeshEdges,
}

impl MeshFaceGroup {
    pub fn new(
        primitive_type: PrimitiveType,
        material: Option<MaterialRef>,
        edges: MeshEdges,
    ) -> MeshFaceGroup {
        MeshFaceGroup {
            primitive_type,
            material,
            edges,
        }
    }
}
