#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum FaceType {
    #[default]
    None = 0,
    Object = 1,
    Position = 2,
    Orientation = 3,
    Ahead = 4,
}
