#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ReputationLevel {
    #[default]
    Hostile = 0,
    Unfriendly = 1,
    Neutral = 2,
    Friendly = 3,
    Ally = 4,
}
