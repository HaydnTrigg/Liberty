use crate::PixelFormat;

#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub struct DisplayMode {
    pub width: u32,
    pub height: u32,
    pub pixel_format: PixelFormat,
}
