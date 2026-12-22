use crate::numerics::Vector4;

pub(crate) struct FixedFunctionConstants;

impl FixedFunctionConstants {
    pub const LIGHTS: usize = 8;

    pub const STAGES: usize = 8;

    pub const TRANSFORM_SLOT: usize = 0;

    pub const LIGHTING_SLOT: usize = 1;

    pub const PIXEL_SLOT: usize = 2;

    pub const DRAW_SLOT: usize = 3;

    pub const NO_TEXTURE: Vector4 = Vector4::new(1.0, 1.0, 1.0, 1.0);
}
