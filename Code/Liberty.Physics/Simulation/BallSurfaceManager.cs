using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class BallSurfaceManager : SurfaceManager
{
	private CompactLedge _compactLedge;

	public override CompactLedge GetSingleConvex() { return _compactLedge; }

	public override void GetMassCenter(ref FloatPoint massCenterOut)
	{
		massCenterOut.SetToZero();
	}

	public override void GetRadiusAndRadiusDeviationToGivenCenter(in FloatPoint center, ref float radius, ref float radiusDeviation)
	{
		throw PhysicsLog.FatalError();
	}
	public override void GetRotationInertia(ref FloatPoint rotationInertiaOut) { throw PhysicsLog.FatalError(); }

	public override void GetAllLedgesWithinRadius(in FloatPoint observerPositionObject, float radius,
		CompactLedge? rootLedge, CompactLedge? otherReferenceLedge,
		BigVectorList<CompactLedge> resultingLedges)
	{
		if (observerPositionObject.SquaredLength() > radius * radius) return;
		resultingLedges.Add(_compactLedge);
	}

	public override void InsertAllLedgesHittingRay(RaySolver raySolver, RealObject objectToInsert)
	{
		throw PhysicsLog.FatalError();
	}

	public BallSurfaceManager()
	{
		_compactLedge = new CompactLedge(0, 1, new FloatPoint[1], 0);
		for (int edgeIndex = 0; edgeIndex < 3; edgeIndex++)
		{
			CompactEdge edge = _compactLedge.GetFirstTriangle().GetEdge(edgeIndex);
			edge.SetOpposite(edge);
		}
	}
}
