#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ExitDoorState {
    #[default]
    Idle = 0,
    FadingOut = 1,
    FadedOut = 2,
}
