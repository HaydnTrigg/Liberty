#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum AiFlag {
    #[default]
    PathFinder = 0,
    Maneuvers = 1,
    None = 2,
}
