#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum HeadTowardStyle {
    #[default]
    Straight = 0,
    Slide = 1,
    Waggle = 2,
}
