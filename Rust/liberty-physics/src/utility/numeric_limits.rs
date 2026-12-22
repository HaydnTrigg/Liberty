pub struct NumericLimits;

impl NumericLimits {
    pub const FLOAT_EPSILON: f32 = 1e-10;
    pub const FLOAT_RESOLUTION: f32 = 1e-6;
    pub const FLOAT_MAX: f32 = 1e20;

    pub const DOUBLE_MAX: f32 = Self::FLOAT_MAX;
    pub const DOUBLE_RESOLUTION: f32 = Self::FLOAT_RESOLUTION;
    pub const DOUBLE_EPSILON: f32 = Self::FLOAT_EPSILON;
    pub const MAX_WORLD_COORDINATE: f32 = 3000.0;

    pub const MAX_OBJECT_SIZE: f32 = 1000.0;
    pub const MIN_EDGE_LENGTH: f32 = 0.01;
    pub const WORLD_RESOLUTION: f32 = Self::MAX_WORLD_COORDINATE * Self::DOUBLE_RESOLUTION;
}
