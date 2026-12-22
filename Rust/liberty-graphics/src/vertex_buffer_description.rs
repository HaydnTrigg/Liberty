use liberty_platform::VertexFormat;

use crate::VertexItem;

#[derive(Clone, Debug, Default)]
pub struct VertexBufferDescription {
    map_coordinates: [VertexItem; Self::MAP_CHANNELS],
    pub is_array_of_structures: bool,
    pub is_indexed: bool,
    pub positions: VertexItem,
    pub normals: VertexItem,
    pub colors: VertexItem,
    pub format: VertexFormat,
    pub vertex_count: i32,
}

const POSITION_NORMAL: VertexFormat = VertexFormat(VertexFormat::Xyz.0 | VertexFormat::Normal.0);
const POSITION_NORMAL_MAP: VertexFormat =
    VertexFormat(POSITION_NORMAL.0 | VertexFormat::Texture1.0);
const POSITION_NORMAL_DIFFUSE_MAP: VertexFormat =
    VertexFormat(POSITION_NORMAL.0 | VertexFormat::Diffuse.0 | VertexFormat::Texture1.0);
const POSITION_NORMAL_TWO_MAPS: VertexFormat =
    VertexFormat(POSITION_NORMAL.0 | VertexFormat::Texture2.0);
const POSITION_NORMAL_DIFFUSE_TWO_MAPS: VertexFormat =
    VertexFormat(POSITION_NORMAL.0 | VertexFormat::Diffuse.0 | VertexFormat::Texture2.0);

impl VertexBufferDescription {
    pub const MAP_CHANNELS: usize = 2;

    pub fn map_coordinates(&self) -> &[VertexItem] {
        &self.map_coordinates
    }

    pub fn map_coordinates_mut(&mut self) -> &mut [VertexItem] {
        &mut self.map_coordinates
    }

    pub fn copy(&self, destination: &mut [u8], format: VertexFormat, start: i32, count: i32) {
        self.copy_from(destination, format, start, count, 0);
    }

    pub fn copy_to(&self, destination: &mut [u8], format: VertexFormat, start: i32, count: i32) {
        self.copy_from(destination, format, start, count, start);
    }

    fn copy_from(
        &self,
        destination: &mut [u8],
        format: VertexFormat,
        start: i32,
        count: i32,
        first: i32,
    ) {
        let same_format = self.format == format;
        if !self.is_array_of_structures {
            if same_format {
                self.copy_same_format(destination, format, start, count, self.is_indexed, first);
            } else if !self.copy_conversion(
                destination,
                format,
                start,
                count,
                self.is_indexed,
                first,
            ) {
                self.copy_items(destination, format, start, count, self.is_indexed, first);
            }
        } else if same_format && !self.is_indexed {
            let size = format.size();
            let source = &self.positions.data.span()[(start * self.positions.stride) as usize
                ..(start * self.positions.stride + count * size) as usize];
            let at = ((start - first) * size) as usize;
            destination[at..at + source.len()].copy_from_slice(source);
        } else if same_format || !self.is_indexed {
            self.copy_items(destination, format, start, count, self.is_indexed, first);
        }
    }

    fn copy_conversion(
        &self,
        destination: &mut [u8],
        format: VertexFormat,
        start: i32,
        count: i32,
        indexed: bool,
        first: i32,
    ) -> bool {
        let (color, sets) = match (self.format, format, indexed) {
            (POSITION_NORMAL, POSITION_NORMAL_DIFFUSE_TWO_MAPS, true) => (false, 0),
            (POSITION_NORMAL, POSITION_NORMAL_TWO_MAPS, true) => (false, 0),
            (POSITION_NORMAL, POSITION_NORMAL_MAP, true) => (false, 0),
            (POSITION_NORMAL_MAP, POSITION_NORMAL_DIFFUSE_TWO_MAPS, _) => (false, 1),
            (POSITION_NORMAL_MAP, POSITION_NORMAL_TWO_MAPS, _) => (false, 1),
            (POSITION_NORMAL_DIFFUSE_MAP, POSITION_NORMAL_DIFFUSE_TWO_MAPS, true) => (true, 1),
            (POSITION_NORMAL_TWO_MAPS, POSITION_NORMAL_DIFFUSE_TWO_MAPS, _) => (false, 2),
            _ => (false, -1),
        };
        if sets < 0 {
            return false;
        }
        self.copy_fixed(
            destination,
            format,
            start,
            count,
            indexed,
            color,
            sets,
            first,
        );
        true
    }

    fn copy_same_format(
        &self,
        destination: &mut [u8],
        format: VertexFormat,
        start: i32,
        count: i32,
        indexed: bool,
        first: i32,
    ) {
        if (format & VertexFormat::XyzRhw) != VertexFormat::None {
            return;
        }
        let sets = format.texture_sets();
        if sets > Self::MAP_CHANNELS as i32 {
            self.copy_items(destination, format, start, count, indexed, first);
            return;
        }
        let normal = (format & VertexFormat::Normal) != VertexFormat::None;
        let color = (format & VertexFormat::Diffuse) != VertexFormat::None;
        let specular = (format & VertexFormat::Specular) != VertexFormat::None;
        if specular && !color {
            return;
        }
        let fixed_layout = normal
            && !specular
            && if indexed {
                !color || sets == 1
            } else {
                !color && sets == 1
            };
        if fixed_layout {
            self.copy_fixed(
                destination,
                format,
                start,
                count,
                indexed,
                color,
                sets,
                first,
            );
        } else {
            self.copy_items(destination, format, start, count, indexed, first);
        }
    }

    #[allow(clippy::too_many_arguments)]
    fn copy_fixed(
        &self,
        destination: &mut [u8],
        format: VertexFormat,
        start: i32,
        count: i32,
        indexed: bool,
        color: bool,
        sets: i32,
        first: i32,
    ) {
        let size = format.size() as usize;
        let color_offset = 24;
        let map_offset = if (format & VertexFormat::Diffuse) != VertexFormat::None {
            28
        } else {
            24
        };
        for vertex in start..start + count {
            let at = (vertex - first) as usize * size;
            let output = &mut destination[at..at + size];
            output[..12].copy_from_slice(self.positions.bytes_of(vertex, indexed, 12, 12));
            output[12..24].copy_from_slice(self.normals.bytes_of(vertex, indexed, 12, 12));
            if color {
                output[color_offset..color_offset + 4]
                    .copy_from_slice(self.colors.bytes_of(vertex, indexed, 4, 4));
            }
            for (set, coordinates) in self.map_coordinates[..sets as usize].iter().enumerate() {
                let offset = map_offset + set * 8;
                output[offset..offset + 8]
                    .copy_from_slice(coordinates.bytes_of(vertex, indexed, 8, 8));
            }
        }
    }

    fn copy_items(
        &self,
        destination: &mut [u8],
        format: VertexFormat,
        start: i32,
        count: i32,
        indexed: bool,
        first: i32,
    ) {
        let source_normal = (self.format & VertexFormat::Normal) != VertexFormat::None;
        let source_color = (self.format & VertexFormat::Diffuse) != VertexFormat::None;
        let source_sets = self.format.texture_sets().min(Self::MAP_CHANNELS as i32);
        let position_size = format.position_size() as usize;
        let normal = (format & VertexFormat::Normal) != VertexFormat::None;
        let color = (format & VertexFormat::Diffuse) != VertexFormat::None;
        let specular = (format & VertexFormat::Specular) != VertexFormat::None;
        let sets = format.texture_sets();
        let size = format.size() as usize;
        for vertex in start..start + count {
            let at = (vertex - first) as usize * size;
            let output = &mut destination[at..at + size];
            output[..12].copy_from_slice(self.positions.bytes_of(
                vertex,
                indexed,
                self.positions.stride,
                12,
            ));
            let mut offset = position_size;
            if normal {
                if source_normal {
                    output[offset..offset + 12].copy_from_slice(self.normals.bytes_of(
                        vertex,
                        indexed,
                        self.normals.stride,
                        12,
                    ));
                }
                offset += 12;
            }
            if color {
                if source_color {
                    output[offset..offset + 4].copy_from_slice(self.colors.bytes_of(
                        vertex,
                        indexed,
                        self.colors.stride,
                        4,
                    ));
                }
                offset += 4;
            }
            if specular {
                offset += 4;
            }
            for set in 0..sets {
                let slot = format.texture_set_size(set) as usize * 4;
                if set < source_sets {
                    let coordinates = &self.map_coordinates[set as usize];
                    let bytes = coordinates.bytes_of(
                        vertex,
                        indexed,
                        coordinates.stride,
                        (coordinates.size as usize).min(slot) as i32,
                    );
                    output[offset..offset + bytes.len()].copy_from_slice(bytes);
                }
                offset += slot;
            }
        }
    }
}
