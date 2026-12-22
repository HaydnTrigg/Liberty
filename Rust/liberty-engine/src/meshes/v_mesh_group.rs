#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub struct VMeshGroup {
    pub material_crc: u32,
    pub start_vertex: u16,
    pub end_vertex: u16,
    pub index_count: u16,
}

impl VMeshGroup {
    pub const fn new(
        material_crc: u32,
        start_vertex: u16,
        end_vertex: u16,
        index_count: u16,
    ) -> VMeshGroup {
        VMeshGroup {
            material_crc,
            start_vertex,
            end_vertex,
            index_count,
        }
    }
}
