using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class PointFaceToNeighborSolver : Solver3D
{
	public FloatPoint NeighborDirectionObject;

	public FloatPoint HesseOfAreaObject;

	public override float GetValue(ref TransformMatrix firstWorldFromObject, ref TransformMatrix secondWorldFromObject)
	{
		FloatPoint hesseWorld = default;
		FloatPoint hesseInPointObject = default;

		secondWorldFromObject.TransformVector(in HesseOfAreaObject, ref hesseWorld);
		firstWorldFromObject.InverseTransformVector(in hesseWorld, ref hesseInPointObject);

		float gradient = hesseInPointObject.DotProduct(in NeighborDirectionObject);
		return gradient;
	}
}
