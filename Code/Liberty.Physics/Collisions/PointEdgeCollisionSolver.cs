using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class PointEdgeCollisionSolver : Solver3D
{
	public float PlaneOffset;

	public FloatPoint PointObject;

	public FloatPoint EdgeStartObject;
	public FloatPoint EdgeDirectionObject;
	public FloatPoint EdgePerpendicularObject;

	public override float GetValue(ref TransformMatrix firstWorldFromObject, ref TransformMatrix secondWorldFromObject)
	{
		PointEdgeCollisionSolver solver = this;

		FloatPoint pointWorld = default;
		FloatPoint edgeStartWorld = default;
		FloatPoint edgeDirectionWorld = default;
		FloatPoint edgePerpendicularWorld = default;
		firstWorldFromObject.TransformPoint(in solver.PointObject, ref pointWorld);
		secondWorldFromObject.TransformPoint(in solver.EdgeStartObject, ref edgeStartWorld);
		secondWorldFromObject.TransformVector(in solver.EdgeDirectionObject, ref edgeDirectionWorld);
		secondWorldFromObject.TransformVector(in solver.EdgePerpendicularObject, ref edgePerpendicularWorld);

		FloatPoint pointToEdgeStart = default;
		pointToEdgeStart.Subtract(in edgeStartWorld, in pointWorld);
		FloatPoint crossProduct = default;
		crossProduct.CalculateCrossProduct(in pointToEdgeStart, in edgeDirectionWorld);
		float edgeDistance = crossProduct.Length();

		float planeDistance = crossProduct.DotProduct(in edgePerpendicularWorld) + PlaneOffset;
		if (planeDistance < edgeDistance) return planeDistance;
		return edgeDistance;
	}
}
