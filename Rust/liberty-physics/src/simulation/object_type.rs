#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum ObjectType {
    #[default]
    None = 0,
    Cluster = 1,
    Polygon = 2,
    Ball = 3,
}
