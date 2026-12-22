#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct MouseEvent {
    pub moved: bool,
    pub button: i32,
    pub pressed: bool,
    pub double_click: bool,
}

impl MouseEvent {
    pub fn new(moved: bool, button: i32, pressed: bool, double_click: bool) -> Self {
        Self {
            moved,
            button,
            pressed,
            double_click,
        }
    }
}
