#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub(crate) struct PixelLayout {
    pub bits: i32,
    pub red_mask: u32,
    pub green_mask: u32,
    pub blue_mask: u32,
    pub alpha_mask: u32,
    pub indexed: bool,
}

impl PixelLayout {
    pub const fn new(
        bits: i32,
        red_mask: u32,
        green_mask: u32,
        blue_mask: u32,
        alpha_mask: u32,
    ) -> Self {
        Self {
            bits,
            red_mask,
            green_mask,
            blue_mask,
            alpha_mask,
            indexed: false,
        }
    }

    pub const fn indexed(bits: i32) -> Self {
        Self {
            bits,
            red_mask: 0,
            green_mask: 0,
            blue_mask: 0,
            alpha_mask: 0,
            indexed: true,
        }
    }

    pub fn bytes(&self) -> i32 {
        (self.bits + 7) / 8
    }

    pub fn pack(&self, red: u8, green: u8, blue: u8, alpha: u8) -> u32 {
        if self.indexed {
            return 0xFFFFFFFF;
        }
        Self::pack_channel(red, self.red_mask)
            | Self::pack_channel(green, self.green_mask)
            | Self::pack_channel(blue, self.blue_mask)
            | Self::pack_channel(alpha, self.alpha_mask)
    }

    fn pack_channel(value: u8, mask: u32) -> u32 {
        if mask == 0 {
            return 0;
        }
        let low = mask.trailing_zeros() as i32;
        let width = mask.count_ones() as i32;
        if width >= 8 {
            ((value as u32) << ((low + width - 8) & 31)) & mask
        } else {
            ((value as u32) >> (8 - width)) << low
        }
    }
}
