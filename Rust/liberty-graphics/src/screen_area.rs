use crate::interop::Viewport;

#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub struct ScreenArea {
    pub x: i32,
    pub y: i32,
}

impl ScreenArea {
    pub fn map(&self, viewport: Viewport) -> Viewport {
        Viewport {
            top_left_x: viewport.top_left_x + self.x as f32,
            top_left_y: viewport.top_left_y + self.y as f32,
            ..viewport
        }
    }
}
