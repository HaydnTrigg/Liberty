use crate::common::Rgb;
use epaint::Color32;
use glam::Vec3;
use liberty_platform::FloatConversion;

#[derive(Clone, Copy, Default)]
pub struct Rgba {
    pub r: u8,
    pub g: u8,
    pub b: u8,
    pub a: u8,
}

impl Rgba {
    pub fn new() -> Self {
        Self {
            r: 0,
            g: 0,
            b: 0,
            a: 0,
        }
    }
    pub fn new_u8_u8_u8_u8(red: u8, green: u8, blue: u8, alpha: u8) -> Self {
        let mut result = Self::new();
        result.set_rgba(red, green, blue, alpha);
        result
    }
    pub fn new_color(color: Vec3) -> Self {
        let mut result = Self::new();
        result.set_rgba(
            Rgba::clamp_byte(FloatConversion::float_to_int(color.x)),
            Rgba::clamp_byte(FloatConversion::float_to_int(color.y)),
            Rgba::clamp_byte(FloatConversion::float_to_int(color.z)),
            255,
        );
        result
    }
    pub fn set_rgba(&mut self, red: u8, green: u8, blue: u8, alpha: u8) {
        self.r = red;
        self.g = green;
        self.b = blue;
        self.a = alpha;
    }
    pub fn set(&mut self, red: f32, green: f32, blue: f32, alpha: f32) {
        self.r = Rgba::clamp_byte(FloatConversion::double_to_int(f64::from(red) * 255.0));
        self.g = Rgba::clamp_byte(FloatConversion::double_to_int(f64::from(green) * 255.0));
        self.b = Rgba::clamp_byte(FloatConversion::double_to_int(f64::from(blue) * 255.0));
        self.a = Rgba::clamp_byte(FloatConversion::double_to_int(f64::from(alpha) * 255.0));
    }
    pub fn get_vector(&self) -> Vec3 {
        Vec3::new(
            f32::from(self.r) * (1.0 / 255.0),
            f32::from(self.g) * (1.0 / 255.0),
            f32::from(self.b) * (1.0 / 255.0),
        )
    }
    pub fn color32(self) -> Color32 {
        Color32::from_rgba_premultiplied(self.r, self.g, self.b, self.a)
    }
    pub fn clamp_byte(value: i32) -> u8 {
        let value = value.clamp(0, 255);
        value as u8
    }
    pub fn component_to_byte(component: f32) -> u8 {
        FloatConversion::double_to_int((f64::from(component) * 255.0 + 0.5).floor()) as u8
    }
    pub fn to_argb(color: Rgba) -> u32 {
        (u32::from(color.a) << 24)
            | (u32::from(color.r) << 16)
            | (u32::from(color.g) << 8)
            | u32::from(color.b)
    }
    pub fn scale(color: Rgba, factor: f32) -> Rgba {
        let mut result = Rgba::new();
        result.r = Rgba::clamp_byte(FloatConversion::float_to_int(f32::from(color.r) * factor));
        result.g = Rgba::clamp_byte(FloatConversion::float_to_int(f32::from(color.g) * factor));
        result.b = Rgba::clamp_byte(FloatConversion::float_to_int(f32::from(color.b) * factor));
        result.a = Rgba::clamp_byte(FloatConversion::float_to_int(f32::from(color.a) * factor));
        result
    }
    pub fn from_argb(color: u32) -> Rgba {
        Rgba::new_u8_u8_u8_u8(
            (color >> 16) as u8,
            (color >> 8) as u8,
            color as u8,
            (color >> 24) as u8,
        )
    }
}

impl From<Rgba> for Rgb {
    fn from(value: Rgba) -> Rgb {
        Rgb {
            r: value.r,
            g: value.g,
            b: value.b,
        }
    }
}
