#[derive(Clone, Copy, Default)]
pub struct TextSize {
    pub width: u32,
    pub height: u32,
}

impl TextSize {
    pub fn new() -> Self {
        Self {
            width: 0,
            height: 0,
        }
    }
    pub fn new_width_height(width: u32, height: u32) -> Self {
        Self { width, height }
    }
}
