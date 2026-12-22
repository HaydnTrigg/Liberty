#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, PartialOrd, Ord)]
pub enum SynapsePolygonStatus {
    #[default]
    Point = 0,
    Edge = 1,
    Triangle = 2,
    Ball = 3,
    MaxLegal = 4,
    Backside = 5,
}
