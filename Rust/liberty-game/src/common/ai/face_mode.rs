#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum FaceMode {
    #[default]
    None = 0,
    Object = 1,
    Point = 2,
    Direction = 3,
    Orientation = 4,
    Turn = 5,
}
