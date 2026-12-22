#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct MouseState {
    pub x: i32,
    pub y: i32,
    pub wheel: i32,
    pub left_down: bool,
    pub right_down: bool,
    pub middle_down: bool,
}

impl MouseState {
    pub fn new(
        x: i32,
        y: i32,
        wheel: i32,
        left_down: bool,
        right_down: bool,
        middle_down: bool,
    ) -> Self {
        Self {
            x,
            y,
            wheel,
            left_down,
            right_down,
            middle_down,
        }
    }
}
