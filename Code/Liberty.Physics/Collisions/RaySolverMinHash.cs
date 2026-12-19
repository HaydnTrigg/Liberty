using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class RaySolverMinHash : RaySolver
{
	public readonly MinHash ResultMinHash = new MinHash(8);
	private readonly RayHit[] _hits;

	public RaySolverMinHash(RayHit[] hits) => _hits = hits;

	public override void Reset(in FloatPoint start, in FloatPoint normalizedDirection, float length)
	{
		base.Reset(start, normalizedDirection, length);
		ResultMinHash.Clear();
	}

	public override void AddHitObject(RealObject realObject, CompactLedge? compactLedge, float hitDistance, ref FloatPoint hitSurfaceDirectionObjectSpace)
	{
		if (ResultMinHash.ElementCount >= MaxRayHits)
		{
			return;
		}

		RayHit rayHit = _hits[ResultMinHash.ElementCount] ??= new RayHit { HitRealObject = realObject };
		rayHit.HitRealObject = realObject;
		rayHit.HitCompactLedge = compactLedge;
		rayHit.HitSurfaceDirectionObjectSpace.Set(in hitSurfaceDirectionObjectSpace);
		rayHit.HitDistance = hitDistance;

		ResultMinHash.Add(rayHit, hitDistance);
	}
}
