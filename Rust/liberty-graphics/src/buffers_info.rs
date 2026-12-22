liberty_platform::open_enum! {
    pub struct ColorDepth(u32) {
        Any = 0,
        Bits16 = 16,
        Bits32 = 32,
    }
}

use crate::AntiAliasing;

#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub struct BuffersInfo {
    pub width: u32,
    pub height: u32,
    pub color_depth: ColorDepth,
    pub depth_bits: u32,
    pub stencil_bits: u32,
    pub presentation_interval: u32,
    pub buffer_count: u32,
    pub flip: bool,
    pub anti_aliasing: AntiAliasing,
}
