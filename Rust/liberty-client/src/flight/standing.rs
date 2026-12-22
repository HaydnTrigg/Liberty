#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum Standing {
    Hostile = -1,
    #[default]
    Neutral = 0,
    Friendly = 1,
}
