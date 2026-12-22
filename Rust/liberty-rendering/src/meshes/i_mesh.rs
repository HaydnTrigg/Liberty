use liberty_platform::VertexFormat;

use crate::meshes::MeshFaceGroup;

pub trait IMesh {
    fn face_group_count(&self) -> i32;

    fn face_group(&self, face_group: i32) -> MeshFaceGroup;

    fn vertex_count(&self) -> i32;

    fn copy_vertices(
        &self,
        destination: &mut [u8],
        vertex_format: VertexFormat,
        start: i32,
        count: i32,
    );

    fn index_count(&self) -> i32;

    fn copy_indices(&self, destination: &mut [u16]);
}
