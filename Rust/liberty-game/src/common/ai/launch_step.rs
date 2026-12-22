#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum LaunchStep {
    #[default]
    None = 0,
    Wait = 1,
    ReadPath = 2,
    FollowPort = 3,
    FirstLeg = 4,
    SecondLeg = 5,
    TurnAround = 6,
}
