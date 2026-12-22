use liberty_files::ini::Numbers;
use liberty_platform::FloatConversion;

pub(crate) struct FxColors;

impl FxColors {
    pub const BYTE_TO_CHANNEL: f32 = 0.003_921_569;

    pub fn mix(start: u32, end: u32, fraction: f32) -> u32 {
        let scaled = FloatConversion::double_to_int(f64::from(fraction * 255.0));
        let start_red = (start >> 16) as i32 & 0xFF;
        let start_green = (start >> 8) as i32 & 0xFF;
        let start_blue = start as i32 & 0xFF;
        let end_red = (end >> 16) as i32 & 0xFF;
        let end_green = (end >> 8) as i32 & 0xFF;
        let end_blue = end as i32 & 0xFF;
        let red = start_red.wrapping_add((end_red - start_red).wrapping_mul(scaled) >> 8);
        let green = start_green.wrapping_add((end_green - start_green).wrapping_mul(scaled) >> 8);
        let blue = start_blue.wrapping_add((end_blue - start_blue).wrapping_mul(scaled) >> 8);
        ((red.wrapping_shl(16) & 0xFF0000) | (green.wrapping_shl(8) & 0xFF00) | (blue & 0xFF))
            as u32
    }

    pub fn mix_smooth(start: u32, end: u32, fraction: f32) -> u32 {
        let scaled = (fraction * -2.0 + 3.0) * fraction * fraction * 255.0;
        let weight = FloatConversion::float_to_int_rounded(scaled) as u16;
        let inverse = (0xFF - weight as i32) as u16;
        let mut result = 0u32;
        let mut shift = 0;
        while shift <= 16 {
            let start_channel = (start >> shift) & 0xFF;
            let end_channel = (end >> shift) & 0xFF;
            let mut channel = ((end_channel.wrapping_mul(weight as u32) as u16 >> 8) as i32
                + (start_channel.wrapping_mul(inverse as u32) as u16 >> 8) as i32)
                as u32;
            if channel > 0xFF {
                channel = 0xFF;
            }
            result |= channel << shift;
            shift += 8;
        }
        result
    }

    pub fn channel_to_byte(channel: f32) -> u32 {
        Numbers::truncate_to_int(f64::from(channel * 255.0)) as u32
    }

    pub fn pack(red: f32, green: f32, blue: f32) -> u32 {
        (Self::channel_to_byte(red) << 16)
            | (Self::channel_to_byte(green) << 8)
            | Self::channel_to_byte(blue)
    }

    pub fn unpack(color: u32) -> (f32, f32, f32) {
        (
            ((color >> 16) & 0xFF) as f32 * Self::BYTE_TO_CHANNEL,
            ((color >> 8) & 0xFF) as f32 * Self::BYTE_TO_CHANNEL,
            (color & 0xFF) as f32 * Self::BYTE_TO_CHANNEL,
        )
    }
}
