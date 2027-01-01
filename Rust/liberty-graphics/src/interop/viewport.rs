use glam::Vec4;

#[derive(Clone, Copy, PartialEq, Debug, Default)]
pub struct Viewport {
    pub top_left_x: f32,
    pub top_left_y: f32,
    pub width: f32,
    pub height: f32,
    pub min_depth: f32,
    pub max_depth: f32,
}

impl Viewport {
    /**
     * Cuts the viewport to the target, and gives the clip space scale (xy) and offset (zw) that keep
     * the picture where the whole viewport would put it. Safari 27 drops the frame when a viewport
     * reaches past its target, though WebGPU allows it.
     */
    pub fn fit(&self, [width, height]: [u32; 2]) -> (Viewport, Vec4) {
        let left = self.top_left_x.floor().clamp(0.0, width as f32);
        let top = self.top_left_y.floor().clamp(0.0, height as f32);
        let right = (self.top_left_x + self.width)
            .floor()
            .clamp(left, width as f32);
        let bottom = (self.top_left_y + self.height)
            .floor()
            .clamp(top, height as f32);
        let fitted = Viewport {
            top_left_x: left,
            top_left_y: top,
            width: right - left,
            height: bottom - top,
            ..*self
        };
        if fitted.is_empty() {
            return (fitted, Vec4::new(1.0, 1.0, 0.0, 0.0));
        }
        let center_x = 2.0 * (self.top_left_x - left) + self.width;
        let center_y = 2.0 * (self.top_left_y - top) + self.height;
        let clip = Vec4::new(
            self.width / fitted.width,
            self.height / fitted.height,
            center_x / fitted.width - 1.0,
            1.0 - center_y / fitted.height,
        );
        (fitted, clip)
    }

    pub fn is_empty(&self) -> bool {
        self.width <= 0.0 || self.height <= 0.0
    }
}
