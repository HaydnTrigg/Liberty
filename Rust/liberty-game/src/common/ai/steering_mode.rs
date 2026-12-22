#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SteeringMode {
    #[default]
    None = 0,
    GiveWay = 1,
    Point = 2,
}
