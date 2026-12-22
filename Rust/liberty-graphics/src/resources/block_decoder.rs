use crate::PixelFormat;

pub(crate) struct BlockDecoder;

impl BlockDecoder {
    pub fn decode(format: PixelFormat, blocks: &[u8], width: i32, height: i32, pixels: &mut [u8]) {
        let block_size = format.block_size();
        let blocks_wide = 1.max((width + 3) / 4);
        let blocks_high = 1.max((height + 3) / 4);
        let mut colors = [0u32; 16];
        let mut palette = [0u32; 4];
        for block_y in 0..blocks_high {
            for block_x in 0..blocks_wide {
                let start = ((block_y * blocks_wide + block_x) * block_size) as usize;
                let block = &blocks[start..start + block_size as usize];
                Self::decode_block(format, block, &mut colors, &mut palette);
                for row in 0..4 {
                    for column in 0..4 {
                        let pixel_x = block_x * 4 + column;
                        let pixel_y = block_y * 4 + row;
                        if pixel_x < width && pixel_y < height {
                            let at = ((pixel_y * width + pixel_x) * 4) as usize;
                            pixels[at..at + 4].copy_from_slice(
                                &colors[(row * 4 + column) as usize].to_le_bytes(),
                            );
                        }
                    }
                }
            }
        }
    }

    fn decode_block(
        format: PixelFormat,
        block: &[u8],
        colors: &mut [u32; 16],
        palette: &mut [u32; 4],
    ) {
        let is_dxt1 = format == PixelFormat::Dxt1;
        let color_block = if is_dxt1 { block } else { &block[8..] };
        let color0 = u16::from_le_bytes([color_block[0], color_block[1]]);
        let color1 = u16::from_le_bytes([color_block[2], color_block[3]]);
        let indices = u32::from_le_bytes([
            color_block[4],
            color_block[5],
            color_block[6],
            color_block[7],
        ]);

        palette[0] = Self::expand565(color0);
        palette[1] = Self::expand565(color1);
        if color0 > color1 || !is_dxt1 {
            palette[2] = Self::mix(palette[0], palette[1], 2, 1, 3);
            palette[3] = Self::mix(palette[0], palette[1], 1, 2, 3);
        } else {
            palette[2] = Self::mix(palette[0], palette[1], 1, 1, 2);
            palette[3] = 0;
        }

        for pixel in 0..16 {
            let color = palette[((indices >> (pixel * 2)) & 3) as usize];
            if is_dxt1 {
                colors[pixel as usize] = color;
            } else {
                colors[pixel as usize] =
                    (color & 0x00FFFFFF) | ((Self::alpha(format, block, pixel) as u32) << 24);
            }
        }
    }

    fn alpha(format: PixelFormat, block: &[u8], pixel: i32) -> u8 {
        if format == PixelFormat::Dxt2 || format == PixelFormat::Dxt3 {
            let nibble = (block[(pixel / 2) as usize] as i32 >> ((pixel & 1) * 4)) & 0xF;
            return (nibble * 17) as u8;
        }

        let alpha0 = block[0] as i32;
        let alpha1 = block[1] as i32;
        let mut bits = 0u64;
        for index in 0..6 {
            bits |= (block[2 + index] as u64) << (index * 8);
        }
        let code = ((bits >> (pixel * 3)) & 7) as i32;
        if code == 0 {
            return alpha0 as u8;
        }
        if code == 1 {
            return alpha1 as u8;
        }
        if alpha0 > alpha1 {
            return (((8 - code) * alpha0 + (code - 1) * alpha1) / 7) as u8;
        }
        match code {
            6 => 0,
            7 => 255,
            _ => (((6 - code) * alpha0 + (code - 1) * alpha1) / 5) as u8,
        }
    }

    fn expand565(color: u16) -> u32 {
        let mut red = (color as u32 >> 11) & 0x1F;
        let mut green = (color as u32 >> 5) & 0x3F;
        let mut blue = color as u32 & 0x1F;
        red = (red << 3) | (red >> 2);
        green = (green << 2) | (green >> 4);
        blue = (blue << 3) | (blue >> 2);
        0xFF000000 | (red << 16) | (green << 8) | blue
    }

    fn mix(first: u32, second: u32, first_weight: u32, second_weight: u32, divisor: u32) -> u32 {
        let mut result = 0xFF000000u32;
        let mut shift = 0;
        while shift < 24 {
            let mixed = (((first >> shift) & 0xFF) * first_weight
                + ((second >> shift) & 0xFF) * second_weight)
                / divisor;
            result |= mixed << shift;
            shift += 8;
        }
        result
    }
}
