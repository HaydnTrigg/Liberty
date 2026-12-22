use liberty_engine::cameras::ViewPane;
use std::hash::Hash;
use std::hash::Hasher;

#[derive(Clone, Copy, Default)]
pub struct ScreenRectangle {
    pub x: i32,
    pub y: i32,
    pub width: i32,
    pub height: i32,
}

impl ScreenRectangle {
    pub fn new() -> Self {
        Self {
            x: 0,
            y: 0,
            width: 0,
            height: 0,
        }
    }
    pub fn new_i32_i32_i32_i32(left: i32, top: i32, width: i32, height: i32) -> Self {
        Self {
            x: left,
            y: top,
            width,
            height,
        }
    }
    pub fn initialize(&mut self, left: i32, top: i32, width: i32, height: i32) {
        self.x = left;
        self.y = top;
        self.width = width;
        self.height = height;
    }
    pub fn leftmost(&self) -> i32 {
        self.x
    }
    pub fn topmost(&self) -> i32 {
        self.y
    }
    pub fn get_width(&self) -> i32 {
        self.width
    }
    pub fn get_height(&self) -> i32 {
        self.height
    }
    pub fn rightmost(&self) -> i32 {
        self.x + self.width - 1
    }
    pub fn bottommost(&self) -> i32 {
        self.y + self.height - 1
    }
    pub fn is_empty(&self) -> bool {
        self.width == 0 || self.height == 0
    }
    pub fn has_area(&self) -> bool {
        self.width > 0 && self.height > 0
    }
    pub fn get_center(&self) -> (i32, i32) {
        (
            (self.leftmost() + self.rightmost()) / 2,
            (self.topmost() + self.bottommost()) / 2,
        )
    }
    pub fn point_is_inside(&self, point_x: i32, point_y: i32) -> bool {
        point_x >= self.leftmost()
            && point_x <= self.rightmost()
            && point_y >= self.topmost()
            && point_y <= self.bottommost()
    }
    pub fn to_view_pane(rectangle: ScreenRectangle) -> ViewPane {
        ViewPane {
            left: rectangle.leftmost(),
            top: rectangle.topmost(),
            right: rectangle.rightmost(),
            bottom: rectangle.bottommost(),
        }
    }
}

impl PartialEq for ScreenRectangle {
    fn eq(&self, other: &Self) -> bool {
        let same = self.x == other.x
            && self.y == other.y
            && self.width == other.width
            && self.height == other.height;
        same || (self.is_empty() && other.is_empty())
    }
    #[allow(clippy::partialeq_ne_impl)]
    fn ne(&self, other: &Self) -> bool {
        let different = self.x != other.x
            || self.y != other.y
            || self.width != other.width
            || self.height != other.height;
        different && (self.has_area() || other.has_area())
    }
}

impl Eq for ScreenRectangle {}

impl Hash for ScreenRectangle {
    fn hash<H: Hasher>(&self, state: &mut H) {
        if self.is_empty() {
            0i32.hash(state);
        } else {
            self.x.hash(state);
            self.y.hash(state);
            self.width.hash(state);
            self.height.hash(state);
        }
    }
}
