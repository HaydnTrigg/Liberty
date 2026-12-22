#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GuideState {
    #[default]
    None = 0,
    Start = 1,
    ToWaypoint = 2,
    Waiting = 3,
    UnderAttack = 4,
    ToLaneEntry = 5,
    ToFreeWaypointEnd = 6,
    ThroughLane = 7,
    ToJoinPoint = 8,
    AtWaypointEnd = 9,
    AtDestination = 10,
    Docking = 11,
    Docked = 12,
}
