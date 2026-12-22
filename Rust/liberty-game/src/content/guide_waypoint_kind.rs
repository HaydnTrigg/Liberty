#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GuideWaypointKind {
    #[default]
    TradeLane = 0,
    StraightFlight = 1,
}
