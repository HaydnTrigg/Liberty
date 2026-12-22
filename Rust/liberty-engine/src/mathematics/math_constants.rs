pub struct MathConstants;

impl MathConstants {
    pub const PI: f32 = std::f32::consts::PI;

    pub const HALF_PI: f32 = Self::PI / 2.0;

    pub const TWO_PI: f32 = Self::PI * 2.0;

    pub const DEGREES_TO_RADIANS: f32 = Self::PI / 180.0;
}
