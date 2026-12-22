#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum MissionMessageType {
    #[default]
    Failed = 0,
    Succeeded = 1,
    Failure = 2,
    Success = 3,
    ShipLost = 4,
    Objective = 5,
    History = 6,
    ObjectiveHistory = 7,
    Start = 8,
}
