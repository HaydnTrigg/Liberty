use crate::PixelFormat;

pub(crate) struct Targa;

impl Targa {
    pub const HEADER_SIZE: i32 = 18;

    pub const INDEXED_TYPE: i32 = 1;

    pub const TRUE_COLOR_TYPE: i32 = 2;

    pub const GRAY_TYPE: i32 = 3;

    pub const RUN_LENGTH_BIT: i32 = 8;

    const TYPE_MASK: i32 = 7;
}

#[derive(Clone, Copy, Debug, Default)]
pub(crate) struct TargaHeader {
    pub id_length: i32,
    pub palette: i32,
    pub image_type: i32,
    pub color_start: i32,
    pub palette_colors: i32,
    pub bits_per_color: i32,
    pub width: i32,
    pub height: i32,
    pub bits_per_pixel: i32,
    pub descriptor: i32,
}

impl TargaHeader {
    pub fn new(file: &[u8]) -> TargaHeader {
        let mut bytes = [0u8; Targa::HEADER_SIZE as usize];
        let length = file.len().min(Targa::HEADER_SIZE as usize);
        bytes[..length].copy_from_slice(&file[..length]);
        TargaHeader {
            id_length: bytes[0] as i32,
            palette: bytes[1] as i32,
            image_type: bytes[2] as i32,
            color_start: u16::from_le_bytes([bytes[3], bytes[4]]) as i32,
            palette_colors: u16::from_le_bytes([bytes[5], bytes[6]]) as i32,
            bits_per_color: bytes[7] as i32,
            width: u16::from_le_bytes([bytes[12], bytes[13]]) as i32,
            height: u16::from_le_bytes([bytes[14], bytes[15]]) as i32,
            bits_per_pixel: bytes[16] as i32,
            descriptor: bytes[17] as i32,
        }
    }

    pub fn is_valid(&self) -> bool {
        self.palette <= 1
            && (self.image_type & !Targa::RUN_LENGTH_BIT) <= Targa::GRAY_TYPE
            && matches!(self.bits_per_pixel, 8 | 15 | 16 | 24 | 32)
    }

    pub fn top_origin(&self) -> bool {
        (self.descriptor & 0x20) != 0
    }

    pub fn right_origin(&self) -> bool {
        (self.descriptor & 0x10) != 0
    }

    pub fn has_palette(&self) -> bool {
        self.palette == 1
    }

    pub fn is_indexed(&self) -> bool {
        (self.image_type & Targa::TYPE_MASK) == Targa::INDEXED_TYPE
    }

    pub fn is_gray(&self) -> bool {
        (self.image_type & Targa::TYPE_MASK) == Targa::GRAY_TYPE
    }

    pub fn has_alpha(&self) -> bool {
        if self.is_indexed() {
            self.bits_per_color == 32
        } else {
            self.bits_per_pixel == 32
        }
    }

    pub fn color_count(&self) -> i32 {
        if self.is_indexed() {
            self.color_start + self.palette_colors
        } else if self.is_gray() {
            256
        } else {
            0
        }
    }
}

#[derive(Clone, Debug)]
pub(crate) struct TargaImage {
    pub format: PixelFormat,
    pub stride: i32,
    pub pixels: Vec<u8>,
    pub palette: Vec<u8>,
}

impl Targa {
    pub fn decode(file: &[u8], header: &TargaHeader, width: i32, height: i32) -> TargaImage {
        let format = if header.is_indexed() && header.has_palette() {
            PixelFormat::P8
        } else if header.bits_per_pixel == 16 {
            PixelFormat::X1R5G5B5
        } else if header.has_alpha() {
            PixelFormat::A8R8G8B8
        } else {
            PixelFormat::R8G8B8
        };
        let indexed = format == PixelFormat::P8;

        let mut palette = vec![0u8; 256 * 3];
        if indexed {
            let entry_bytes = header.bits_per_color >> 3;
            let palette_start = Self::HEADER_SIZE + header.id_length;
            for entry in 0..256 {
                for component in 0..entry_bytes {
                    let index = entry * entry_bytes + component;
                    if (index as usize) < palette.len() {
                        palette[index as usize] = Self::byte_at(
                            file,
                            palette_start as i64
                                + (entry * entry_bytes + entry_bytes - component - 1) as i64,
                        );
                    }
                }
            }
        }

        let stride = width * format.layout().bytes();
        let mut pixels = vec![0u8; 0.max(height * stride) as usize];
        let start = Self::HEADER_SIZE
            + header.id_length
            + if indexed { header.color_count() * 3 } else { 0 };
        let row_bytes = if indexed { width } else { stride };
        for row in 0..height {
            let source = start as i64 + row as i64 * stride as i64;
            let destination = (if header.top_origin() == header.right_origin() {
                row
            } else {
                height - row - 1
            }) * stride;
            if header.right_origin() {
                for column in 0..row_bytes {
                    pixels[(destination + row_bytes - column - 1) as usize] =
                        Self::byte_at(file, source + column as i64);
                }
            } else {
                Self::copy(
                    file,
                    source,
                    &mut pixels[destination as usize..(destination + stride) as usize],
                );
            }
        }
        TargaImage {
            format,
            stride,
            pixels,
            palette,
        }
    }

    fn byte_at(file: &[u8], index: i64) -> u8 {
        if index >= 0 && (index as usize) < file.len() {
            file[index as usize]
        } else {
            0
        }
    }

    fn copy(file: &[u8], offset: i64, destination: &mut [u8]) {
        if offset >= file.len() as i64 {
            return;
        }
        let source = &file[offset as usize..];
        let length = source.len().min(destination.len());
        destination[..length].copy_from_slice(&source[..length]);
    }
}
