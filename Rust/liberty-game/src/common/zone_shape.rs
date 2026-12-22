#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ZoneShape {
    #[default]
    None = 0,
    Sphere = 1,
    Ellipsoid = 2,
    Box = 3,
    Cylinder = 4,
    Ring = 5,
    Mesh = 6,
}
