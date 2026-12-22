#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum WayResult {
    #[default]
    Found = 0,
    Clear = 1,
    Outside = 2,
    NoWay = 3,
    NothingToAvoid = 4,
}
