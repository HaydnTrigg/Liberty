#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum NavMapObjectKind {
    #[default]
    Solar = 0,
    Player = 1,
    Waypoint = 2,
    Objective = 3,
}
