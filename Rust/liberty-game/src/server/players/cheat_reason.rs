#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum CheatReason {
    #[default]
    None = 0,
    Assets = 1,
    NotSold = 2,
    Class = 3,
    Overloaded = 4,
}
