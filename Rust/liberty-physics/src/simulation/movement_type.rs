#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, PartialOrd, Ord)]
pub enum MovementType {
    #[default]
    None = 0,
    Moving = 1,
    Slow = 2,
    Calm = 3,
    NotSimulated = 4,
    StaticPhantom = 5,
    Static = 6,
    GetMinDistances = 7,
}
