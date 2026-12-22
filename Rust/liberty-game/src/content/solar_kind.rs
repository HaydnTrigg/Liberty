#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SolarKind {
    None = -1,
    #[default]
    Big = 0,
    Defensive = 1,
    KillableNeutral = 2,
    Background = 3,
}
