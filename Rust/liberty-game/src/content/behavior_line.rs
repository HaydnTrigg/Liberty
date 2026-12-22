#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BehaviorLine {
    None = -1,
    #[default]
    EnterFollowDistance = 0,
    ExitFollowDistance = 1,
    EnterNearTether = 2,
    EnterFarTether = 3,
    ExitFarTether = 4,
    GoToPositive = 5,
    GoToFlat = 6,
    GoToNegative = 7,
    FollowPositiveApproachOff = 8,
    FollowFlat = 9,
    FollowNegative = 10,
    GivingUp = 11,
}
