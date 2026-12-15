using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal abstract class SurfaceManager
{
	public abstract CompactLedge? GetSingleConvex();

	public abstract void GetMassCenter(ref FloatPoint massCenterOut);
	public abstract void GetRadiusAndRadiusDeviationToGivenCenter(in FloatPoint center, ref float radius, ref float radiusDeviation);
	public abstract void GetRotationInertia(ref FloatPoint rotationInertiaOut);

	public abstract void GetAllLedgesWithinRadius(in FloatPoint observerPositionObjectSpace, float radius,
		CompactLedge? rootLedge, CompactLedge? otherReferenceLedge,
		BigVectorList<CompactLedge> resultingLedges);

	public abstract void InsertAllLedgesHittingRay(RaySolver raySolver, RealObject realObject);

	public virtual void AddReferenceToLedge() { }
	public virtual void RemoveReferenceToLedge() { }
}
