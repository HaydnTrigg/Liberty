use glam::Vec4;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct AppearanceColor {
    pub color: Vec4,
    pub opacity: f32,
}

impl AppearanceColor {
    pub const fn new(color: Vec4, opacity: f32) -> AppearanceColor {
        AppearanceColor { color, opacity }
    }
}
