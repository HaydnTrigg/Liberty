#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct OctreeNodeData {
    pub x: i32,
    pub y: i32,
    pub z: i32,
    pub raster_level: i32,
    pub size_level: i32,
}
