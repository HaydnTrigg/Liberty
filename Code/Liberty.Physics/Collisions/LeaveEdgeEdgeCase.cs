using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal struct LeaveEdgeEdgeCase
{
	public CompactEdge Face;
	public CompactEdge Point;
	public FloatPoint PointInFaceSpace;
	public LedgePointCache PointCache;
	public LedgePointCache FaceCache;
	public FloatPoint NormalInFaceSpace;
	public FloatPoint HesseInFaceSpace;
}
