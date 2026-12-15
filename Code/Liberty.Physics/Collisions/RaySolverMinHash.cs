using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class RaySolverMinHash : RaySolver
{
	private readonly MinHash _outputMinHash = new MinHash(8);
	private readonly RayHit[] _hits = new RayHit[MaxRayHits];

	public MinHash GetResultMinHash() { return _outputMinHash; }

	public RaySolverMinHash(RaySolverTemplate solverTemplate) : base(solverTemplate)
	{
		;
	}

	public override void AddHitObject(RealObject realObject, CompactLedge? compactLedge, float hitDistance, ref FloatPoint hitSurfaceDirectionObjectSpace)
	{
		if (_outputMinHash.ElementCount >= MaxRayHits)
		{
			return;
		}

		RayHit rayHit = _hits[_outputMinHash.ElementCount] ??= new RayHit { HitRealObject = realObject };
		rayHit.HitRealObject = realObject;
		rayHit.HitCompactLedge = compactLedge;
		rayHit.HitSurfaceDirectionObjectSpace.Set(in hitSurfaceDirectionObjectSpace);
		rayHit.HitDistance = hitDistance;

		_outputMinHash.Add(rayHit, hitDistance);
	}
}
