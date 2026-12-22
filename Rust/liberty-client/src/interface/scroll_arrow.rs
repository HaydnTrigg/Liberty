#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ScrollArrow {
    None = -1,
    #[default]
    Up = 0,
    Down = 1,
}
