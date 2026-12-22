#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum WordEnd {
    None = -1,
    #[default]
    Space = 0,
    LineFeed = 1,
    TextEnd = 2,
    TooWide = 3,
}
