use crate::meshes::LodMode;

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct RenderOptions {
    pub lod: LodMode,
    pub skip_culling: bool,
    pub skip_children: bool,
    pub local_scale: bool,
    pub no_vertex_buffer: bool,
}
