using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal struct CompactLedgeMassCenterFinder
{
	public FloatPoint WeightedPointSum;
	public float SquaredNormalLengthSum;
	public float DeterminantSum;

	public FloatPoint GetMassCenter()
	{
		FloatPoint massCenter = default; massCenter.SetMultiple(in WeightedPointSum, 1.0f / DeterminantSum);
		return massCenter;
	}

	public CompactLedgeMassCenterFinder()
	{
		DeterminantSum = 0.0f;
		SquaredNormalLengthSum = 0.0f;
		WeightedPointSum.SetToZero();
	}

	public void IntegrateTriangle(CompactLedge ledge, CompactTriangle triangle)
	{
		CompactEdge edge = triangle.GetFirstEdge();
		ref readonly FloatPoint startPoint = ref CompactLedgeSolver.GetObjectCoordinates(edge, ledge);
		ref readonly FloatPoint nextPoint = ref CompactLedgeSolver.GetObjectCoordinates(edge.GetNext(), ledge);
		ref readonly FloatPoint previousPoint = ref CompactLedgeSolver.GetObjectCoordinates(edge.GetPrevious(), ledge);

		FloatPoint surfaceNormal = default; surfaceNormal.SetPerpendicularToThreePoints(in startPoint, in previousPoint, in nextPoint);
		float determinant = surfaceNormal.DotProduct(in startPoint);

		SquaredNormalLengthSum += surfaceNormal.SquaredLength();
		DeterminantSum += determinant;
		WeightedPointSum.AddMultiple(in startPoint, determinant * 0.25f);
		WeightedPointSum.AddMultiple(in nextPoint, determinant * 0.25f);
		WeightedPointSum.AddMultiple(in previousPoint, determinant * 0.25f);
	}

	public void IntegrateLedge(CompactLedge ledge)
	{
		CompactTriangle triangle;
		int triangleIndex;
		for (triangleIndex = 0, triangle = ledge.GetFirstTriangle();
			triangleIndex < ledge.GetTriangleCount();
			triangleIndex++, triangle = triangle.GetNextTriangle())
		{
			IntegrateTriangle(ledge, triangle);
		}
	}

	public void IntegrateLedges(BigVectorList<CompactLedge> ledges)
	{
		for (int ledgeIndex = ledges.Count() - 1; ledgeIndex >= 0; ledgeIndex--)
		{
			CompactLedge ledge = ledges.ElementAt(ledgeIndex);
			IntegrateLedge(ledge);
		}
	}
}
