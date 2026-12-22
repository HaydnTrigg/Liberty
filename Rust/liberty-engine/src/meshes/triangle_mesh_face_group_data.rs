#[derive(Clone, Debug, Default, PartialEq)]
pub struct TriangleMeshFaceGroupData {
    pub material_id: u32,

    pub strip: bool,

    pub face_indices: Option<Vec<u16>>,

    pub min_vertex: i32,

    pub max_vertex: i32,

    pub edge_indices: Option<Vec<u16>>,

    pub edge_angles: Option<Vec<f32>>,
}
