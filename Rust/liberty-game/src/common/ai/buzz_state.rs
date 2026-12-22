#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BuzzState {
    #[default]
    HeadToward = 0,
    PassBy = 1,
    HeadAway = 2,
}
