#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum UserZoneType {
    #[default]
    Sphere = 0,
    Box = 1,
    ObjectSphere = 2,
}
