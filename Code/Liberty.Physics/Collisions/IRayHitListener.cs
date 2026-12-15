using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal interface IRayHitListener
{
	void AddHitObject(RealObject realObject, CompactLedge? compactLedge, float hitDistance, ref FloatPoint hitSurfaceDirectionObjectSpace);
}
