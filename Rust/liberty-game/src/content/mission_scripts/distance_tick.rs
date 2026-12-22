#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum DistanceTick {
    #[default]
    TickAlways = 0,
    TickTowards = 1,
    TickAway = 2,
}
