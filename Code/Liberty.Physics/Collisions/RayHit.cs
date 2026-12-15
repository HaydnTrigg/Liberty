using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class RayHit
{
	public FloatPoint HitSurfaceDirectionObjectSpace;

	public required RealObject HitRealObject;

	public CompactLedge? HitCompactLedge;

	public float HitDistance;
}
