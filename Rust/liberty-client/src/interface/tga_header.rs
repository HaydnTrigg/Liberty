use liberty_graphics::PixelFormat;

#[derive(Clone, Copy, Default)]
pub struct TgaHeader {
    pub id_length: u8,
    pub color_map_type: u8,
    pub image_type: u8,
    pub color_map_first: i16,
    pub color_map_length: i16,
    pub color_map_bits: u8,
    pub x_origin: i16,
    pub y_origin: i16,
    pub width: i16,
    pub height: i16,
    pub bits: u8,
    pub descriptor: u8,
}

impl TgaHeader {
    pub const SIZE: i32 = 18;
    const IMAGE_KIND_MASK: i32 = 7;
    const COLOR_MAPPED_KIND: i32 = 1;
    const GRAYSCALE_KIND: i32 = 3;
    pub fn read(file: &[u8]) -> TgaHeader {
        let short = |offset: usize| i16::from_le_bytes([file[offset], file[offset + 1]]);
        TgaHeader {
            id_length: file[0],
            color_map_type: file[1],
            image_type: file[2],
            color_map_first: short(3),
            color_map_length: short(5),
            color_map_bits: file[7],
            x_origin: short(8),
            y_origin: short(10),
            width: short(12),
            height: short(14),
            bits: file[16],
            descriptor: file[17],
        }
    }
    pub fn has_alpha(&self) -> bool {
        if self.image_type as i32 & Self::IMAGE_KIND_MASK == Self::COLOR_MAPPED_KIND {
            return self.color_map_bits == 32;
        }
        self.bits == 32
    }
    pub fn color_map_size(&self) -> i32 {
        match self.image_type as i32 & Self::IMAGE_KIND_MASK {
            Self::COLOR_MAPPED_KIND => self.color_map_length as i32 + self.color_map_first as i32,
            Self::GRAYSCALE_KIND => 256,
            _ => 0,
        }
    }
    pub fn format(&self) -> PixelFormat {
        let kind = self.image_type as i32 & Self::IMAGE_KIND_MASK;
        if kind == Self::COLOR_MAPPED_KIND && self.color_map_type == 1 {
            PixelFormat::P8
        } else if self.bits == 16 {
            PixelFormat::X1R5G5B5
        } else if kind == Self::GRAYSCALE_KIND {
            PixelFormat::Unknown
        } else if self.has_alpha() {
            PixelFormat::A8R8G8B8
        } else {
            PixelFormat::R8G8B8
        }
    }
    pub fn pixels(&self) -> i32 {
        if self.image_type as i32 & Self::IMAGE_KIND_MASK == Self::COLOR_MAPPED_KIND {
            return (self.color_map_size() + 6) * 3 + self.id_length as i32;
        }
        self.id_length as i32 + Self::SIZE
    }
}
