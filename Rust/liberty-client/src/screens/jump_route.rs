#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum JumpRoute {
    #[default]
    None = 0,
    Waypoints = 1,
    Objectives = 2,
}
