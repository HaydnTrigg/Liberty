using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class TwoPointDistanceSolver : Solver3D
{
	public FloatPoint FirstPointObject;
	public FloatPoint SecondPointObject;
	public FloatPoint NormalizedDirectionWorldAtStart;

	public override float GetValue(ref TransformMatrix firstWorldFromObject, ref TransformMatrix secondWorldFromObject)
	{
		TwoPointDistanceSolver solver = this;

		FloatPoint firstPointWorld = default;
		FloatPoint secondPointWorld = default;
		firstWorldFromObject.TransformPoint(in solver.FirstPointObject, ref firstPointWorld);
		secondWorldFromObject.TransformPoint(in solver.SecondPointObject, ref secondPointWorld);
		FloatPoint directionWorld = default;
		directionWorld.Subtract(in secondPointWorld, in firstPointWorld);
		float squaredDistance = directionWorld.SquaredLength();

		const float LinearFactor = 1.2f;

		float linearDistance = directionWorld.DotProduct(in NormalizedDirectionWorldAtStart) * LinearFactor;

		if (linearDistance * MathF.Abs(linearDistance) < squaredDistance)
		{
			return linearDistance;
		}

		return MathF.Sqrt(squaredDistance);
	}
}
