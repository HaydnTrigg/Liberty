use crate::resources::PixelLayout;

pub(crate) struct PixelConversion;

impl PixelConversion {
    #[allow(clippy::too_many_arguments)]
    pub fn convert(
        destination: &mut [u8],
        destination_width: i32,
        destination_height: i32,
        destination_pitch: i32,
        destination_layout: PixelLayout,
        source: &[u8],
        source_width: i32,
        source_height: i32,
        source_pitch: i32,
        source_layout: PixelLayout,
        palette: &[u8],
        alpha_map: &[u8],
    ) {
        if destination_width <= 0
            || destination_height <= 0
            || source_width <= 0
            || source_height <= 0
        {
            return;
        }

        let destination_bytes = destination_layout.bytes();
        let source_bytes = source_layout.bytes();

        if destination_width == source_width
            && destination_height == source_height
            && Self::same_layout(destination_layout, source_layout)
            && destination_bytes == source_bytes
        {
            let row_bytes = (destination_width * destination_bytes) as usize;
            for row in 0..destination_height {
                let from = (row * source_pitch) as usize;
                let to = (row * destination_pitch) as usize;
                destination[to..to + row_bytes].copy_from_slice(&source[from..from + row_bytes]);
            }
            return;
        }

        let indexed = source_layout.indexed;
        if indexed && palette.is_empty() {
            return;
        }

        let gray = !indexed
            && Self::width(source_layout.red_mask) == 8
            && source_layout.green_mask == 0
            && source_layout.blue_mask == 0;
        let pixel_alpha = !indexed && source_layout.alpha_mask != 0;

        for destination_y in 0..destination_height {
            let source_y =
                (destination_y as i64 * source_height as i64 / destination_height as i64) as i32;
            let source_row = &source[(source_y * source_pitch) as usize..];
            let mut destination_pixel = destination_y * destination_pitch;

            for destination_x in 0..destination_width {
                let source_x =
                    (destination_x as i64 * source_width as i64 / destination_width as i64) as i32;
                let red: u8;
                let green: u8;
                let blue: u8;
                let mut alpha: u8 = if !alpha_map.is_empty() {
                    alpha_map[(source_y * source_width + source_x) as usize]
                } else {
                    0xFF
                };

                if indexed {
                    let entry = source_row[source_x as usize] as usize * 3;
                    red = palette[entry];
                    green = palette[entry + 1];
                    blue = palette[entry + 2];
                } else {
                    let start = (source_x * source_bytes) as usize;
                    let pixel = Self::read_pixel(&source_row[start..start + source_bytes as usize]);
                    red = Self::channel(pixel, source_layout.red_mask);
                    if gray {
                        green = red;
                        blue = red;
                    } else {
                        green = Self::channel(pixel, source_layout.green_mask);
                        blue = Self::channel(pixel, source_layout.blue_mask);
                    }
                    if pixel_alpha {
                        alpha = Self::channel(pixel, source_layout.alpha_mask);
                    }
                }

                if destination_bytes == 1 {
                    destination[destination_pixel as usize] = red;
                } else {
                    let packed = destination_layout.pack(red, green, blue, alpha);
                    for index in 0..destination_bytes {
                        destination[(destination_pixel + index) as usize] =
                            (packed >> (index * 8)) as u8;
                    }
                }
                destination_pixel += destination_bytes;
            }
        }
    }

    fn same_layout(left: PixelLayout, right: PixelLayout) -> bool {
        if left.indexed || right.indexed {
            left.indexed == right.indexed
        } else {
            left.red_mask == right.red_mask
                && left.green_mask == right.green_mask
                && left.blue_mask == right.blue_mask
                && left.alpha_mask == right.alpha_mask
        }
    }

    fn read_pixel(pixel: &[u8]) -> u32 {
        let mut value = 0u32;
        for (index, byte) in pixel.iter().enumerate() {
            value |= (*byte as u32) << ((index * 8) & 31);
        }
        value
    }

    fn width(mask: u32) -> i32 {
        mask.count_ones() as i32
    }

    fn channel(pixel: u32, mask: u32) -> u8 {
        let width = Self::width(mask);
        if width <= 0 {
            return 0;
        }
        let value = (pixel & mask) >> mask.trailing_zeros();
        if width >= 8 {
            return (value >> (width - 8)) as u8;
        }
        let mut result = 0u32;
        let mut position = 8 - width;
        while position > -width {
            result |= if position >= 0 {
                value << position
            } else {
                value >> -position
            };
            position -= width;
        }
        result as u8
    }
}
