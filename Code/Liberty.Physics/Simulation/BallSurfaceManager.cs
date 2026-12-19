using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;
using System.Collections.Generic;
using System.Diagnostics;

namespace Liberty.Physics.Simulation;

internal class BallSurfaceManager : SurfaceManager
{
	private CompactLedge _compactLedge;

	public override CompactLedge GetSingleConvex() => _compactLedge;

	public override void GetMassCenter(ref FloatPoint massCenterOut) => massCenterOut.SetToZero();

	public override void GetRadiusAndRadiusDeviationToGivenCenter(in FloatPoint center, ref float radius, ref float radiusDeviation) =>
		throw new UnreachableException();
	public override void GetRotationInertia(ref FloatPoint rotationInertiaOut) => throw new UnreachableException();

	public override void GetAllLedgesWithinRadius(in FloatPoint observerPositionObject, float radius,
		CompactLedge? rootLedge, CompactLedge? otherReferenceLedge,
		List<CompactLedge> resultingLedges)
	{
		if (observerPositionObject.SquaredLength() > radius * radius) return;
		resultingLedges.Add(_compactLedge);
	}

	public override void InsertAllLedgesHittingRay(RaySolver raySolver, RealObject objectToInsert) => throw new UnreachableException();

	public BallSurfaceManager()
	{
		_compactLedge = new CompactLedge(0, 1, new FloatPoint[1], 0);
		for (int edgeIndex = 0; edgeIndex < 3; edgeIndex++)
		{
			CompactEdge edge = _compactLedge.FirstTriangle.GetEdge(edgeIndex);
			edge.Opposite = edge;
		}
	}
}
