#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SteeringKind {
    #[default]
    None = 0,
    ProbeRays = 1,
    UserZone = 2,
    WayRound = 3,
    GiveWay = 4,
}
