#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct DrawOptions {
    pub persistent_vertices: bool,
    pub persistent_indices: bool,
    pub has_depth: bool,
    pub sorted: bool,
    pub no_vertex_buffer: bool,
    pub prebound: bool,
    pub no_alpha_test: bool,
}
