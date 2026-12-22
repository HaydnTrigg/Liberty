#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum CoordinateIndex {
    #[default]
    X = 0,
    Y = 1,
    Z = 2,
}
