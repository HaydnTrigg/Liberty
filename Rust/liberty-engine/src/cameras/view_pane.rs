#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub struct ViewPane {
    pub left: i32,
    pub top: i32,
    pub right: i32,
    pub bottom: i32,
}

impl ViewPane {
    pub const fn new(left: i32, top: i32, right: i32, bottom: i32) -> ViewPane {
        ViewPane {
            left,
            top,
            right,
            bottom,
        }
    }
    pub const fn width(&self) -> i32 {
        self.right - self.left + 1
    }
}
