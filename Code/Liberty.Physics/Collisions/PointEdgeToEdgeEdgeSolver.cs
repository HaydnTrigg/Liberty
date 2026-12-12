using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class PointEdgeToEdgeEdgeSolver : Solver3D
{
	public FloatPoint PointObject;
	public FloatPoint NeighborEdgeDirectionObject;

	public FloatPoint EdgeStartObject;
	public FloatPoint EdgeDirectionObject;

	public override float GetValue(ref TransformMatrix firstWorldFromObject, ref TransformMatrix secondWorldFromObject)
	{
		PointEdgeToEdgeEdgeSolver solver = this;

		FloatPoint pointWorld = default;
		FloatPoint neighborEdgeDirectionWorld = default;
		FloatPoint edgeStartWorld = default;
		FloatPoint edgeDirectionWorld = default;
		firstWorldFromObject.TransformPoint(in solver.PointObject, ref pointWorld);
		firstWorldFromObject.TransformVector(in solver.NeighborEdgeDirectionObject, ref neighborEdgeDirectionWorld);
		secondWorldFromObject.TransformPoint(in solver.EdgeStartObject, ref edgeStartWorld);
		secondWorldFromObject.TransformVector(in solver.EdgeDirectionObject, ref edgeDirectionWorld);

		FloatPoint edgeStartToPoint = default;
		edgeStartToPoint.Subtract(in pointWorld, in edgeStartWorld);

		FloatPoint perpendicular = default;
		perpendicular.CalculateCrossProduct(in edgeDirectionWorld, in edgeStartToPoint);
		perpendicular.CalculateCrossProductAndNormalize(in perpendicular, in edgeDirectionWorld);
		float projection = perpendicular.DotProduct(in neighborEdgeDirectionWorld);

		return projection;
	}
}
