namespace Liberty.Physics.Collisions;

internal enum CollisionType
{
	None = 0x00,
	PointPointCollision = 0x10,
	PointPointToPointEdge = 0x11,
	PointFaceCollision = 0x20,
	PointFaceToNeighbor = 0x21,
	PointEdgeCollision = 0x30,
	PointEdgeToPointFace = 0x31,
	PointEdgeToEdgeEdge = 0x32,
	EdgeEdgeCollision = 0x40,
	EdgeEdgeParallel = 0x41,
	EdgeEdgeToPointFace = 0x42,
}
