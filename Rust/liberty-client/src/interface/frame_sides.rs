#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct FrameSides {
    pub top: bool,
    pub right: bool,
    pub bottom: bool,
    pub left: bool,
}

impl FrameSides {
    pub fn new(top: bool, right: bool, bottom: bool, left: bool) -> Self {
        Self {
            top,
            right,
            bottom,
            left,
        }
    }
    pub fn top(&self) -> bool {
        self.top
    }
    pub fn set_top(&mut self, value: bool) {
        self.top = value;
    }
    pub fn right(&self) -> bool {
        self.right
    }
    pub fn set_right(&mut self, value: bool) {
        self.right = value;
    }
    pub fn bottom(&self) -> bool {
        self.bottom
    }
    pub fn set_bottom(&mut self, value: bool) {
        self.bottom = value;
    }
    pub fn left(&self) -> bool {
        self.left
    }
    pub fn set_left(&mut self, value: bool) {
        self.left = value;
    }
    pub fn all() -> FrameSides {
        FrameSides::new(true, true, true, true)
    }
    pub fn top_only() -> FrameSides {
        FrameSides::new(true, false, false, false)
    }
    pub fn left_and_right() -> FrameSides {
        FrameSides::new(false, true, false, true)
    }
}
