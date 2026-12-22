#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum WayRoundState {
    #[default]
    Found = 0,
    AwayFromPlanet = 1,
    TurningBack = 2,
    None = 3,
}
