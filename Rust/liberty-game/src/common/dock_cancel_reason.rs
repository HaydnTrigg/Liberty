#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum DockCancelReason {
    #[default]
    TooFar = 0,
    LaneDisrupted = 1,
    TargetTooFast = 2,
    TargetLost = 3,
    CruiseBlocked = 4,
    FormationLost = 5,
    GaveUp = 6,
}
