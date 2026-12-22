use liberty_files::utf::UtfEntry;

use super::v_mesh_ref::{read_u16, read_u32};

const HEADER_SIZE: usize = 16;

#[derive(Clone, Debug, Default, PartialEq)]
pub struct VWireData {
    mesh_crc: u32,
    start_vertex: u16,
    vertex_count: u16,
    indices: Vec<u16>,
}

impl VWireData {
    pub const FILE_NAME: &str = "VWireData";

    fn new(data: &[u8]) -> VWireData {
        let count = read_u16(data, 12) as usize;
        VWireData {
            mesh_crc: read_u32(data, 4),
            start_vertex: read_u16(data, 8),
            vertex_count: read_u16(data, 10),
            indices: (0..count)
                .map(|index| read_u16(data, HEADER_SIZE + index * 2))
                .collect(),
        }
    }

    pub fn mesh_crc(&self) -> u32 {
        self.mesh_crc
    }

    pub fn start_vertex(&self) -> u16 {
        self.start_vertex
    }

    pub fn vertex_count(&self) -> u16 {
        self.vertex_count
    }

    pub fn indices(&self) -> &[u16] {
        &self.indices
    }

    pub fn read(directory: &UtfEntry) -> Option<VWireData> {
        let bytes = directory.read_all(Self::FILE_NAME)?;
        if bytes.len() < HEADER_SIZE
            || bytes.len() < HEADER_SIZE + read_u16(&bytes, 12) as usize * 2
        {
            return None;
        }
        Some(VWireData::new(&bytes))
    }
}
