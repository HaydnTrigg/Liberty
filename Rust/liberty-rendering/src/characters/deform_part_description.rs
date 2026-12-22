use super::DeformPartMeshDescriptionRef;

#[derive(Clone, Debug, Default)]
pub struct DeformPartDescription {
    pub mesh_count: i32,

    pub meshes: Vec<DeformPartMeshDescriptionRef>,

    pub file_name: Option<String>,

    pub skip_first_lod: bool,

    pub skip_high_lods: bool,

    pub dynamic_lod_count: u32,
}
