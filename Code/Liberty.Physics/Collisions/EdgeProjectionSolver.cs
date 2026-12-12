using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class EdgeProjectionSolver : Solver3D
{
	public FloatPoint PointObject;

	public FloatPoint EdgeStartObject;
	public FloatPoint EdgeDirectionObject;

	public override float GetValue(ref TransformMatrix firstWorldFromObject, ref TransformMatrix secondWorldFromObject)
	{
		EdgeProjectionSolver solver = this;

		FloatPoint pointWorld = default;
		FloatPoint edgeStartWorld = default;
		FloatPoint edgeDirectionWorld = default;
		firstWorldFromObject.TransformPoint(in solver.PointObject, ref pointWorld);
		secondWorldFromObject.TransformPoint(in solver.EdgeStartObject, ref edgeStartWorld);
		secondWorldFromObject.TransformVector(in solver.EdgeDirectionObject, ref edgeDirectionWorld);

		FloatPoint pointToEdgeStart = default;
		pointToEdgeStart.Subtract(in edgeStartWorld, in pointWorld);
		float projection = pointToEdgeStart.DotProduct(in edgeDirectionWorld);
		return projection;
	}
}
