#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum RelativePlacement {
    #[default]
    Point = 0,
    Directional = 1,
    Relative = 2,
}
