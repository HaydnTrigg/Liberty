const FILE_HEADER_SIZE: usize = 14;

const INFO_HEADER_SIZE: usize = 40;

const COMPRESSION_RGB: u32 = 0;

const COMPRESSION_BIT_FIELDS: u32 = 3;

pub struct BitmapFile<'a> {
    pub width: i32,
    pub height: i32,
    pub bit_count: u16,
    pub bit_fields: bool,
    pub masks: [u32; 3],
    pub row_bytes: usize,
    pub rows: &'a [u8],
    top_down: bool,
    palette: Vec<u32>,
}

fn channel(value: u32, mask: u32) -> u32 {
    if mask == 0 {
        return 0;
    }
    let shift = mask.trailing_zeros();
    ((value & mask) >> shift) * 255 / (mask >> shift)
}

impl<'a> BitmapFile<'a> {
    pub fn parse(bytes: &'a [u8]) -> Option<Self> {
        if bytes.len() < FILE_HEADER_SIZE + INFO_HEADER_SIZE || !bytes.starts_with(b"BM") {
            return None;
        }
        let u32_at = |offset: usize| -> Option<u32> {
            Some(u32::from_le_bytes(
                bytes.get(offset..offset + 4)?.try_into().ok()?,
            ))
        };
        let header = FILE_HEADER_SIZE;
        let header_size = u32_at(header)? as usize;
        let width = u32_at(header + 4)? as i32;
        let signed_height = u32_at(header + 8)? as i32;
        let bit_count = u16::from_le_bytes([bytes[header + 14], bytes[header + 15]]);
        let compression = u32_at(header + 16)?;
        let colors_used = u32_at(header + 32)? as usize;
        let height = signed_height.abs();
        if width <= 0 || height == 0 || header_size < INFO_HEADER_SIZE {
            return None;
        }
        let bit_fields = compression == COMPRESSION_BIT_FIELDS;
        let mut masks = match bit_count {
            16 => [0x7C00, 0x03E0, 0x001F],
            32 => [0xFF0000, 0x00FF00, 0x0000FF],
            _ => [0; 3],
        };
        let mut masks_size = 0;
        if bit_fields {
            let start = header + INFO_HEADER_SIZE;
            masks = [u32_at(start)?, u32_at(start + 4)?, u32_at(start + 8)?];
            if header_size == INFO_HEADER_SIZE {
                masks_size = 12;
            }
        } else if compression != COMPRESSION_RGB {
            return None;
        }
        let palette_start = header + header_size + masks_size;
        let palette_count = match bit_count {
            1 | 4 | 8 if colors_used != 0 => colors_used,
            1 | 4 | 8 => 1 << bit_count,
            _ => 0,
        };
        let palette = (0..palette_count)
            .map(|index| u32_at(palette_start + index * 4).unwrap_or(0) & 0xFFFFFF)
            .collect();
        let row_bytes = (width as usize * bit_count as usize).div_ceil(32) * 4;
        let start = u32_at(10)? as usize;
        let rows = bytes.get(start..start + row_bytes * height as usize)?;
        Some(Self {
            width,
            height,
            bit_count,
            bit_fields,
            masks,
            row_bytes,
            rows,
            top_down: signed_height < 0,
            palette,
        })
    }

    pub fn pixels(&self) -> Option<Vec<u32>> {
        let (width, height) = (self.width as usize, self.height as usize);
        let bits = self.bit_count as usize;
        let mut pixels = vec![0u32; width * height];
        for (scan, row) in self.rows.chunks_exact(self.row_bytes).enumerate() {
            let y = if self.top_down {
                scan
            } else {
                height - 1 - scan
            };
            for x in 0..width {
                let masked = |value: u32| {
                    (channel(value, self.masks[0]) << 16)
                        | (channel(value, self.masks[1]) << 8)
                        | channel(value, self.masks[2])
                };
                pixels[y * width + x] = match bits {
                    1 | 4 | 8 => {
                        let bit = x * bits;
                        let index =
                            (row[bit / 8] >> (8 - bits - bit % 8)) & ((1u16 << bits) - 1) as u8;
                        self.palette.get(index as usize).copied().unwrap_or(0)
                    }
                    16 => masked(u16::from_le_bytes([row[x * 2], row[x * 2 + 1]]) as u32),
                    24 => u32::from_le_bytes([row[x * 3], row[x * 3 + 1], row[x * 3 + 2], 0]),
                    32 => {
                        let value = u32::from_le_bytes(row[x * 4..x * 4 + 4].try_into().ok()?);
                        if self.bit_fields {
                            masked(value)
                        } else {
                            value & 0xFFFFFF
                        }
                    }
                    _ => return None,
                };
            }
        }
        Some(pixels)
    }
}
