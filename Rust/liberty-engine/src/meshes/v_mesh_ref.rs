use liberty_files::utf::UtfEntry;

use crate::mathematics::Vector;

const RECORD_SIZE: usize = 60;

#[derive(Clone, Debug, Default, PartialEq)]
pub struct VMeshRef {
    pub mesh_crc: u32,

    pub start_vertex: u16,

    pub vertex_count: u16,

    pub start_index: u16,

    pub index_count: u16,

    pub start_group: u16,

    pub group_count: u16,

    pub bounding_box: [f32; 6],

    pub center: Vector,

    pub radius: f32,
}

impl VMeshRef {
    pub const FILE_NAME: &str = "VMeshRef";

    pub fn read(directory: &UtfEntry) -> VMeshRef {
        let Some(data) = directory
            .read_all(Self::FILE_NAME)
            .filter(|bytes| bytes.len() >= RECORD_SIZE)
        else {
            return VMeshRef::default();
        };
        let mut bounding_box = [0.0f32; 6];
        for (index, value) in bounding_box.iter_mut().enumerate() {
            *value = read_f32(&data, 20 + index * 4);
        }
        VMeshRef {
            mesh_crc: read_u32(&data, 4),
            start_vertex: read_u16(&data, 8),
            vertex_count: read_u16(&data, 10),
            start_index: read_u16(&data, 12),
            index_count: read_u16(&data, 14),
            start_group: read_u16(&data, 16),
            group_count: read_u16(&data, 18),
            bounding_box,
            center: Vector::new(
                read_f32(&data, 44),
                read_f32(&data, 48),
                read_f32(&data, 52),
            ),
            radius: read_f32(&data, 56),
        }
    }
}

pub(crate) fn read_u16(data: &[u8], offset: usize) -> u16 {
    u16::from_le_bytes([data[offset], data[offset + 1]])
}

pub(crate) fn read_u32(data: &[u8], offset: usize) -> u32 {
    u32::from_le_bytes([
        data[offset],
        data[offset + 1],
        data[offset + 2],
        data[offset + 3],
    ])
}

pub(crate) fn read_f32(data: &[u8], offset: usize) -> f32 {
    f32::from_bits(read_u32(data, offset))
}
