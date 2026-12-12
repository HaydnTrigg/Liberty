using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class EdgeEdgeParallelSolver : Solver3D
{
	public FloatPoint FirstEdgeDirectionObject;
	public FloatPoint SecondEdgeDirectionObject;

	public override float GetValue(ref TransformMatrix firstWorldFromObject, ref TransformMatrix secondWorldFromObject)
	{
		FloatPoint firstEdgeDirectionWorld = default;
		FloatPoint secondEdgeDirectionWorld = default;

		firstWorldFromObject.TransformVector(in FirstEdgeDirectionObject, ref firstEdgeDirectionWorld);
		secondWorldFromObject.TransformVector(in SecondEdgeDirectionObject, ref secondEdgeDirectionWorld);

		FloatPoint unscaledNormal = default;
		unscaledNormal.CalculateCrossProduct(in firstEdgeDirectionWorld, in secondEdgeDirectionWorld);
		float squaredNormalLength = unscaledNormal.SquaredLength();
		return squaredNormalLength;
	}
}
