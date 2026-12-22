#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum WindowEventType {
    #[default]
    Released = 0,
    Pressed = 1,
    DoubleClicked = 2,
}
