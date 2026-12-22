#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct Rectangle {
    pub x: i32,
    pub y: i32,
    pub width: i32,
    pub height: i32,
}

impl Rectangle {
    pub fn new(x: i32, y: i32, width: i32, height: i32) -> Self {
        Self {
            x,
            y,
            width,
            height,
        }
    }

    pub fn fitted(width: i32, height: i32, area_width: i32, area_height: i32) -> Self {
        if width <= 0 || height <= 0 || area_width <= 0 || area_height <= 0 {
            return Self::new(0, 0, area_width, area_height);
        }
        let scale = (area_width as f64 / width as f64).min(area_height as f64 / height as f64);
        let fitted_width = (width as f64 * scale).round_ties_even() as i32;
        let fitted_height = (height as f64 * scale).round_ties_even() as i32;
        Self::new(
            (area_width - fitted_width) / 2,
            (area_height - fitted_height) / 2,
            fitted_width,
            fitted_height,
        )
    }

    pub fn left(&self) -> i32 {
        self.x
    }

    pub fn top(&self) -> i32 {
        self.y
    }

    pub fn right(&self) -> i32 {
        self.x.wrapping_add(self.width)
    }

    pub fn bottom(&self) -> i32 {
        self.y.wrapping_add(self.height)
    }
}
