use liberty_files::utf::UtfEntry;
use liberty_platform::{PrimitiveType, VertexFormat};

use super::v_mesh_ref::{read_u16, read_u32};
use super::{MeshElement, VMeshGroup};

const GROUP_INDICES_FLAG: u32 = 1 << 0;

const HEADER_SIZE: i32 = 16;
const GROUP_SIZE: i32 = 12;

const ELEMENTS: [(MeshElement, VertexFormat, i32); 6] = [
    (MeshElement::Points, VertexFormat::PositionMask, 12),
    (MeshElement::BlendWeights, VertexFormat::XyzB4, 48),
    (MeshElement::Normals, VertexFormat::Normal, 12),
    (MeshElement::Uv0, VertexFormat::Texture1, 8),
    (MeshElement::Uv1, VertexFormat::Texture2, 8),
    (MeshElement::Color0, VertexFormat::Diffuse, 4),
];

#[derive(Clone, Debug, Default, PartialEq)]
pub struct VMeshData {
    bytes: Vec<u8>,
    has_group_indices: bool,
    primitive_type: PrimitiveType,
    vertex_format: VertexFormat,
    vertex_count: i32,
    groups: Vec<VMeshGroup>,
    indices: Vec<u16>,
    vertex_offset: i32,
}

impl VMeshData {
    pub const FILE_NAME: &str = "VMeshData";

    fn new(bytes: Vec<u8>) -> VMeshData {
        let data = &bytes[..];
        let has_group_indices = (read_u32(data, 0) & GROUP_INDICES_FLAG) != 0;
        let primitive_type = PrimitiveType(read_u32(data, 4));
        let group_count = read_u16(data, 8) as i32;
        let index_count = read_u16(data, 10) as i32;
        let vertex_format = VertexFormat(read_u16(data, 12) as u32);
        let vertex_count = read_u16(data, 14) as i32;
        let mut groups = Vec::with_capacity(group_count as usize);
        for group in 0..group_count {
            let record = (HEADER_SIZE + group * GROUP_SIZE) as usize;
            groups.push(VMeshGroup::new(
                read_u32(data, record),
                read_u16(data, record + 4),
                read_u16(data, record + 6),
                read_u16(data, record + 8),
            ));
        }
        let index_start = HEADER_SIZE + group_count * GROUP_SIZE;
        let indices = (0..index_count)
            .map(|index| read_u16(data, (index_start + index * 2) as usize))
            .collect();
        let vertex_offset = index_start + index_count * 2;
        VMeshData {
            bytes,
            has_group_indices,
            primitive_type,
            vertex_format,
            vertex_count,
            groups,
            indices,
            vertex_offset,
        }
    }

    pub fn bytes(&self) -> &[u8] {
        &self.bytes
    }

    pub fn has_group_indices(&self) -> bool {
        self.has_group_indices
    }

    pub fn primitive_type(&self) -> PrimitiveType {
        self.primitive_type
    }

    pub fn vertex_format(&self) -> VertexFormat {
        self.vertex_format
    }

    pub fn vertex_count(&self) -> i32 {
        self.vertex_count
    }

    pub fn groups(&self) -> &[VMeshGroup] {
        &self.groups
    }

    pub fn indices(&self) -> &[u16] {
        &self.indices
    }

    pub fn vertex_offset(&self) -> i32 {
        self.vertex_offset
    }

    pub fn read(directory: &UtfEntry) -> Option<VMeshData> {
        let bytes = directory.read_all(Self::FILE_NAME)?;
        if bytes.len() < HEADER_SIZE as usize {
            return None;
        }
        let header = &bytes[..];
        let size = HEADER_SIZE as i64
            + read_u16(header, 8) as i64 * GROUP_SIZE as i64
            + read_u16(header, 10) as i64 * 2
            + VertexFormat(read_u16(header, 12) as u32).size() as i64 * read_u16(header, 14) as i64;
        if (bytes.len() as i64) < size {
            None
        } else {
            Some(VMeshData::new(bytes))
        }
    }

    pub fn get_element(&self, element: MeshElement, start_vertex: i32) -> Option<(i32, i32, i32)> {
        if !Self::has_element(self.vertex_format, element) {
            return None;
        }
        let stride = self.vertex_format.size();
        let offset = self.vertex_offset
            + stride * start_vertex
            + Self::element_offset(self.vertex_format, element);
        let size = Self::element_size(element);
        Some((offset, size, stride))
    }

    pub fn has_element(vertex_format: VertexFormat, element: MeshElement) -> bool {
        for (entry, mask, _) in ELEMENTS {
            if entry != element {
                continue;
            }
            if (mask & VertexFormat::TextureCountMask) != VertexFormat::None {
                return (vertex_format & VertexFormat::TextureCountMask) >= mask;
            }
            return (mask & vertex_format) != VertexFormat::None;
        }
        false
    }

    pub fn element_offset(vertex_format: VertexFormat, element: MeshElement) -> i32 {
        let mut offset = 0;
        if Self::has_element(vertex_format, element) {
            for (entry, _, size) in ELEMENTS {
                if entry == element {
                    break;
                }
                if Self::has_element(vertex_format, entry) {
                    offset += size;
                }
            }
        }
        offset
    }

    pub fn element_size(element: MeshElement) -> i32 {
        for (entry, _, size) in ELEMENTS {
            if entry == element {
                return size;
            }
        }
        0
    }
}
