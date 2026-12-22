#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, PartialOrd, Ord)]
pub enum CollisionType {
    #[default]
    None = 0,
    PointPointCollision = 1,
    PointPointToPointEdge = 2,
    PointFaceCollision = 3,
    PointFaceToNeighbor = 4,
    PointEdgeCollision = 5,
    PointEdgeToPointFace = 6,
    PointEdgeToEdgeEdge = 7,
    EdgeEdgeCollision = 8,
    EdgeEdgeParallel = 9,
    EdgeEdgeToPointFace = 10,
}
