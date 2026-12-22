#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GotoType {
    #[default]
    Object = 0,
    Position = 1,
    Spline = 2,
    None = 3,
}
