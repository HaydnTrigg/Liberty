using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class EdgeEdgeCollisionSolver : Solver3D
{
	public FloatPoint FirstEdgePointObject;
	public FloatPoint FirstEdgeDirectionObject;

	public FloatPoint SecondEdgePointObject;
	public FloatPoint SecondEdgeDirectionObject;

	public float DistanceSign;

	public override float GetValue(ref TransformMatrix firstWorldFromObject, ref TransformMatrix secondWorldFromObject)
	{
		FloatPoint firstEdgeDirectionWorld = default;
		FloatPoint secondEdgeDirectionWorld = default;

		FloatPoint firstEdgePointWorld = default;
		FloatPoint secondEdgePointWorld = default;

		firstWorldFromObject.TransformVector(in FirstEdgeDirectionObject, ref firstEdgeDirectionWorld);
		firstWorldFromObject.TransformPoint(in FirstEdgePointObject, ref firstEdgePointWorld);

		secondWorldFromObject.TransformVector(in SecondEdgeDirectionObject, ref secondEdgeDirectionWorld);
		secondWorldFromObject.TransformPoint(in SecondEdgePointObject, ref secondEdgePointWorld);

		FloatPoint unscaledNormal = default;
		unscaledNormal.CalculateCrossProduct(in firstEdgeDirectionWorld, in secondEdgeDirectionWorld);

		float distance = unscaledNormal.DotProduct(in firstEdgePointWorld) - unscaledNormal.DotProduct(in secondEdgePointWorld);
		float inverseNormalLength = FloatMath.InverseSqrt(unscaledNormal.SquaredLength());
		distance *= inverseNormalLength;
		return distance * DistanceSign;
	}
}
