#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum MissionSolarState {
    #[default]
    NotMade = 0,
    InSpace = 1,
    Destroyed = 2,
}
