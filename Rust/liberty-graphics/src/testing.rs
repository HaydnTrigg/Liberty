use std::cell::Cell;

use liberty_files::profile::ProfileSection;

use crate::PixelFormat;
use crate::resources::{BlockDecoder, Dds, DdsHeader, PixelConversion};
use crate::textures::{FormatMaps, Targa, TargaHeader};

pub struct DdsInfo {
    pub width: u32,
    pub height: u32,
    pub format: PixelFormat,
    pub file_levels: u32,
    pub cube: bool,
    pub compressed: bool,
}

pub struct TargaInfo {
    pub width: i32,
    pub height: i32,
    pub valid: bool,
}

pub struct TargaPixels {
    pub format: PixelFormat,
    pub stride: i32,
    pub pixels: Vec<u8>,
    pub palette: Vec<u8>,
}

pub fn dds_header(file: &[u8]) -> Option<DdsInfo> {
    let mut header = DdsHeader::default();
    if !Dds::try_read_header(file, &mut header) {
        return None;
    }
    Some(DdsInfo {
        width: header.width,
        height: header.height,
        format: header.format,
        file_levels: header.file_levels(),
        cube: header.cube,
        compressed: header.compressed(),
    })
}

pub const DDS_HEADER_SIZE: i32 = Dds::HEADER_SIZE;

pub fn level_size(format: PixelFormat, width: i32, height: i32) -> i32 {
    format.level_size(width, height)
}

pub fn row_bytes(format: PixelFormat, width: i32) -> i32 {
    format.row_bytes(width)
}

pub fn decode_blocks(format: PixelFormat, blocks: &[u8], width: i32, height: i32) -> Vec<u8> {
    let mut pixels = vec![0u8; (width * height * 4) as usize];
    BlockDecoder::decode(format, blocks, width, height, &mut pixels);
    pixels
}

#[allow(clippy::too_many_arguments)]
pub fn convert(
    destination_format: PixelFormat,
    width: i32,
    height: i32,
    source: &[u8],
    source_pitch: i32,
    source_format: PixelFormat,
    palette: &[u8],
) -> Vec<u8> {
    let pitch = destination_format.row_bytes(width);
    let mut destination = vec![0u8; (pitch * height) as usize];
    PixelConversion::convert(
        &mut destination,
        width,
        height,
        pitch,
        destination_format.layout(),
        source,
        width,
        height,
        source_pitch,
        source_format.layout(),
        palette,
        &[],
    );
    destination
}

pub fn targa_header(file: &[u8]) -> TargaInfo {
    let header = TargaHeader::new(file);
    TargaInfo {
        width: header.width,
        height: header.height,
        valid: header.is_valid(),
    }
}

pub fn decode_targa(file: &[u8], width: i32, height: i32) -> TargaPixels {
    let header = TargaHeader::new(file);
    let image = Targa::decode(file, &header, width, height);
    TargaPixels {
        format: image.format,
        stride: image.stride,
        pixels: image.pixels,
        palette: image.palette,
    }
}

pub fn choose_format(source: PixelFormat) -> PixelFormat {
    let maps = FormatMaps::new(ProfileSection::none());
    let mut format = PixelFormat::Unknown;
    maps.choose(source, &mut format);
    format
}

thread_local! {
    static DETAILED_TRACE: Cell<bool> = const { Cell::new(false) };
}

pub fn set_detailed_trace(detailed: bool) {
    DETAILED_TRACE.set(detailed);
}

pub fn detailed_trace() -> bool {
    DETAILED_TRACE.get()
}

thread_local! {
    static VERTEX_TRACE: Cell<bool> = const { Cell::new(false) };
}

pub fn set_vertex_trace(enabled: bool) {
    VERTEX_TRACE.with(|trace| trace.set(enabled));
}

pub(crate) fn vertex_trace() -> bool {
    VERTEX_TRACE.with(Cell::get)
}

pub(crate) fn hash(bytes: &[u8]) -> u64 {
    bytes.iter().fold(0xcbf29ce484222325, |hash, byte| {
        (hash ^ *byte as u64).wrapping_mul(0x100000001b3)
    })
}
