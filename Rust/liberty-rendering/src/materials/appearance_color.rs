use liberty_graphics::numerics::Vector4;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct AppearanceColor {
    pub color: Vector4,
    pub opacity: f32,
}

impl AppearanceColor {
    pub const fn new(color: Vector4, opacity: f32) -> AppearanceColor {
        AppearanceColor { color, opacity }
    }
}
