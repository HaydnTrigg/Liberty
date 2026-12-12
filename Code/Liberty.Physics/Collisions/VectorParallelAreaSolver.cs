using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal sealed class VectorParallelAreaSolver : Solver3D
{
	public FloatPoint EdgeDirectionObject;

	public FloatPoint HesseOfAreaObject;

	public override float GetValue(ref TransformMatrix firstWorldFromObject, ref TransformMatrix secondWorldFromObject)
	{
		VectorParallelAreaSolver solver = this;
		FloatPoint edgeDirectionWorld = default;
		firstWorldFromObject.TransformVector(in solver.EdgeDirectionObject, ref edgeDirectionWorld);

		FloatPoint hesseOfAreaWorld = default;
		secondWorldFromObject.TransformVector(in solver.HesseOfAreaObject, ref hesseOfAreaWorld);

		float normalComponent = edgeDirectionWorld.DotProduct(in hesseOfAreaWorld);
		return normalComponent;
	}
}
