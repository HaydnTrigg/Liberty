use crate::PixelFormat;
use crate::graphics_device::GraphicsDevice;
use crate::resources::Texture;

pub(crate) struct Dds;

const MAGIC: u32 = 0x20534444;
const FLAGS_PITCH: u32 = 0x8;
const FLAGS_MIP_MAP: u32 = 0x20000;
const PIXEL_FOUR_CC: u32 = 0x4;
const PIXEL_RGB: u32 = 0x40;
const PIXEL_ALPHA_PIXELS: u32 = 0x1;
const PIXEL_ALPHA: u32 = 0x2;
const PIXEL_LUMINANCE: u32 = 0x20000;
const CAPS2_CUBE_MAP: u32 = 0x200;
const DXT_FOUR_CC: u32 = 0x545844;

#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub(crate) struct DdsHeader {
    pub flags: u32,
    pub width: u32,
    pub height: u32,
    pub pitch: u32,
    pub mip_map_count: u32,
    pub four_cc: u32,
    pub bit_count: u32,
    pub format: PixelFormat,
    pub cube: bool,
}

impl DdsHeader {
    pub fn file_levels(&self) -> u32 {
        if (self.flags & FLAGS_MIP_MAP) != 0 {
            1.max(self.mip_map_count)
        } else {
            1
        }
    }

    pub fn compressed(&self) -> bool {
        (self.flags & FLAGS_PITCH) == 0
    }
}

impl Dds {
    pub const HEADER_SIZE: i32 = 4 + 124;

    pub fn try_read_header(file: &[u8], header: &mut DdsHeader) -> bool {
        *header = DdsHeader::default();
        if file.len() < Self::HEADER_SIZE as usize || Self::read(file, 0) != MAGIC {
            return false;
        }
        let header_bytes = &file[4..];
        *header = DdsHeader {
            flags: Self::read(header_bytes, 4),
            width: Self::read(header_bytes, 12),
            height: Self::read(header_bytes, 8),
            pitch: Self::read(header_bytes, 16),
            mip_map_count: Self::read(header_bytes, 24),
            four_cc: Self::read(header_bytes, 80),
            bit_count: Self::read(header_bytes, 84),
            format: Self::format_of(
                Self::read(header_bytes, 76),
                Self::read(header_bytes, 80),
                Self::read(header_bytes, 84),
                Self::read(header_bytes, 88),
                Self::read(header_bytes, 92),
                Self::read(header_bytes, 96),
                Self::read(header_bytes, 100),
            ),
            cube: (Self::read(header_bytes, 108) & CAPS2_CUBE_MAP) != 0,
        };
        true
    }

    fn read(header: &[u8], offset: usize) -> u32 {
        u32::from_le_bytes([
            header[offset],
            header[offset + 1],
            header[offset + 2],
            header[offset + 3],
        ])
    }

    pub fn dxt_format(four_cc: u32) -> PixelFormat {
        if (four_cc & 0xFFFFFF) != DXT_FOUR_CC {
            return PixelFormat::Unknown;
        }
        match four_cc >> 24 {
            0x31 => PixelFormat::Dxt1,
            0x32 => PixelFormat::Dxt2,
            0x33 => PixelFormat::Dxt3,
            0x34 => PixelFormat::Dxt4,
            0x35 => PixelFormat::Dxt5,
            _ => PixelFormat::Unknown,
        }
    }

    fn format_of(
        flags: u32,
        four_cc: u32,
        bits: u32,
        red: u32,
        green: u32,
        blue: u32,
        alpha: u32,
    ) -> PixelFormat {
        if (flags & PIXEL_FOUR_CC) != 0 {
            return Self::dxt_format(four_cc);
        }
        let has_alpha = (flags & PIXEL_ALPHA_PIXELS) != 0;
        if (flags & PIXEL_RGB) != 0 {
            return match bits {
                32 if red == 0xFF0000 && green == 0xFF00 && blue == 0xFF => {
                    if has_alpha && alpha == 0xFF000000 {
                        PixelFormat::A8R8G8B8
                    } else {
                        PixelFormat::X8R8G8B8
                    }
                }
                24 if red == 0xFF0000 && green == 0xFF00 && blue == 0xFF => PixelFormat::R8G8B8,
                16 if red == 0xF800 && green == 0x7E0 && blue == 0x1F => PixelFormat::R5G6B5,
                16 if red == 0x7C00 && green == 0x3E0 && blue == 0x1F => {
                    if has_alpha && alpha == 0x8000 {
                        PixelFormat::A1R5G5B5
                    } else {
                        PixelFormat::X1R5G5B5
                    }
                }
                16 if red == 0xF00 && green == 0xF0 && blue == 0xF => {
                    if has_alpha && alpha == 0xF000 {
                        PixelFormat::A4R4G4B4
                    } else {
                        PixelFormat::X4R4G4B4
                    }
                }
                _ => PixelFormat::Unknown,
            };
        }
        if (flags & PIXEL_ALPHA) != 0 && bits == 8 {
            return PixelFormat::A8;
        }
        if (flags & PIXEL_LUMINANCE) != 0 {
            return match bits {
                8 => PixelFormat::L8,
                16 => PixelFormat::A8L8,
                _ => PixelFormat::Unknown,
            };
        }
        PixelFormat::Unknown
    }

    pub fn load(device: &GraphicsDevice, file: &[u8], cube: bool) -> Option<Texture> {
        let mut header = DdsHeader::default();
        if !Self::try_read_header(file, &mut header)
            || header.format == PixelFormat::Unknown
            || header.cube != cube
        {
            return None;
        }

        let file_format = header.format;
        let format = if file_format == PixelFormat::R8G8B8 {
            PixelFormat::X8R8G8B8
        } else {
            file_format
        };
        let width = header.width as i32;
        let height = if cube { width } else { header.height as i32 };
        let file_levels = header.file_levels() as i32;
        let faces = if cube { 6 } else { 1 };
        if width <= 0 || height <= 0 {
            return None;
        }

        let mut data_size: i64 = 0;
        for level in 0..file_levels {
            data_size +=
                file_format.level_size(1.max(width >> level), 1.max(height >> level)) as i64;
        }
        if (file.len() as i64) < Self::HEADER_SIZE as i64 + data_size * faces {
            return None;
        }

        let make_mips = file_levels == 1
            && cube
            && (format == PixelFormat::A8R8G8B8 || format == PixelFormat::X8R8G8B8);
        let texture = Texture::create(
            device,
            format,
            width,
            height,
            if make_mips { 0 } else { file_levels },
            cube,
        )?;

        let mut offset = Self::HEADER_SIZE as usize;
        for face in 0..faces as i32 {
            let mut upper: Option<Vec<u8>> = None;
            for level in 0..file_levels {
                let level_width = 1.max(width >> level);
                let level_height = 1.max(height >> level);
                let level_size = file_format.level_size(level_width, level_height) as usize;
                let source = &file[offset..offset + level_size];
                offset += level_size;
                if level >= texture.levels() {
                    continue;
                }

                let pixels = if file_format == PixelFormat::R8G8B8 {
                    Self::widen_r8g8b8(source, level_width, level_height)
                } else {
                    source.to_vec()
                };
                texture.upload_level(face, level, &pixels, format.row_bytes(level_width));
                upper = Some(pixels);
            }

            let mut level = 1;
            while make_mips && level < texture.levels() {
                let Some(source) = upper.as_ref() else {
                    break;
                };
                let lower = Self::box_filter(
                    source,
                    texture.level_width(level - 1),
                    texture.level_height(level - 1),
                    texture.level_width(level),
                    texture.level_height(level),
                );
                texture.upload_level(face, level, &lower, texture.level_width(level) * 4);
                upper = Some(lower);
                level += 1;
            }
        }
        Some(texture)
    }

    fn widen_r8g8b8(source: &[u8], width: i32, height: i32) -> Vec<u8> {
        let count = (width * height) as usize;
        let mut pixels = vec![0u8; count * 4];
        for pixel in 0..count {
            pixels[pixel * 4] = source[pixel * 3];
            pixels[pixel * 4 + 1] = source[pixel * 3 + 1];
            pixels[pixel * 4 + 2] = source[pixel * 3 + 2];
            pixels[pixel * 4 + 3] = 0xFF;
        }
        pixels
    }

    fn box_filter(
        source: &[u8],
        source_width: i32,
        source_height: i32,
        width: i32,
        height: i32,
    ) -> Vec<u8> {
        let mut result = vec![0u8; (width * height * 4) as usize];
        for row in 0..height {
            let source_top = (row * 2).min(source_height - 1);
            let source_bottom = (row * 2 + 1).min(source_height - 1);
            for column in 0..width {
                let source_left = (column * 2).min(source_width - 1);
                let source_right = (column * 2 + 1).min(source_width - 1);
                for channel in 0..4 {
                    let at = |y: i32, x: i32| {
                        source[((y * source_width + x) * 4 + channel) as usize] as i32
                    };
                    let sum = at(source_top, source_left)
                        + at(source_top, source_right)
                        + at(source_bottom, source_left)
                        + at(source_bottom, source_right);
                    result[((row * width + column) * 4 + channel) as usize] = ((sum + 2) / 4) as u8;
                }
            }
        }
        result
    }
}
