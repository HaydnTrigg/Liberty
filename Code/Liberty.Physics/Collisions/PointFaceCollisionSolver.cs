using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class PointFaceCollisionSolver : Solver3D
{
	public FloatPoint PointObject;

	public FloatPoint HesseOfAreaObject;
	public FloatPoint PointOfAreaObject;

	public override float GetValue(ref TransformMatrix firstWorldFromObject, ref TransformMatrix secondWorldFromObject)
	{
		PointFaceCollisionSolver solver = this;
		FloatPoint pointWorld = default;
		firstWorldFromObject.TransformPoint(in solver.PointObject, ref pointWorld);

		FloatPoint hesseOfAreaWorld = default, pointOfAreaWorld = default;
		secondWorldFromObject.TransformPoint(in solver.PointOfAreaObject, ref pointOfAreaWorld);
		secondWorldFromObject.TransformVector(in solver.HesseOfAreaObject, ref hesseOfAreaWorld);

		FloatPoint pointMinusAreaWorld = default;
		pointMinusAreaWorld.Subtract(in pointWorld, in pointOfAreaWorld);
		float distance = pointMinusAreaWorld.DotProduct(in hesseOfAreaWorld);
		return distance;
	}
}
