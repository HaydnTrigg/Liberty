#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum NpcDirectiveType {
    #[default]
    Avoidance = 0,
    Delay = 1,
    Idle = 2,
    GotoShip = 3,
    GotoSpline = 4,
    GotoPosition = 5,
    Trail = 6,
    Follow = 7,
    Guide = 8,
    GuideShip = 9,
    Face = 10,
    SetLifeTime = 11,
    SetPriority = 12,
    StayInRange = 13,
    StayOutOfRange = 14,
    MakeNewFormation = 15,
    FollowPlayer = 16,
    BreakFormation = 17,
    CancelObjective = 18,
    Dock = 19,
    InstantTradelane = 20,
    Launch = 21,
    WaitForPlayerManeuver = 22,
    TractorBeam = 23,
}
