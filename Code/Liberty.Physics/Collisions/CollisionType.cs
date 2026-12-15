namespace Liberty.Physics.Collisions;

internal enum CollisionType
{
	None,
	PointPointCollision,
	PointPointToPointEdge,
	PointFaceCollision,
	PointFaceToNeighbor,
	PointEdgeCollision,
	PointEdgeToPointFace,
	PointEdgeToEdgeEdge,
	EdgeEdgeCollision,
	EdgeEdgeParallel,
	EdgeEdgeToPointFace,
}
