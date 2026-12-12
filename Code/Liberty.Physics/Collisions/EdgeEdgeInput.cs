using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class EdgeEdgeInput
{
	public FixedArray2<FloatPoint> SecondEdgePoints;
	public FixedArray2<FloatPoint> FirstEdgePointsInSecondSpace;
	public FloatPoint FirstEdgeDirectionInSecondSpace;
	public FloatPoint SecondEdgeDirection;
	public CompactEdge FirstEdge;
	public CompactEdge SecondEdge;
	public LedgePointCache FirstEdgeCache;
	public LedgePointCache SecondEdgeCache;
	public FloatPoint EdgeDirectionsCrossProduct;

	public EdgeEdgeInput(CompactEdge firstEdge, CompactEdge secondEdge, LedgePointCache firstEdgeCache, LedgePointCache secondEdgeCache)
	{
		FirstEdge = firstEdge;
		SecondEdge = secondEdge;
		ref readonly FloatPoint firstEdgeStart = ref CompactLedgeSolver.GetObjectCoordinates(FirstEdge, firstEdgeCache);
		ref readonly FloatPoint firstEdgeEnd = ref CompactLedgeSolver.GetObjectCoordinates(FirstEdge.GetNext(), firstEdgeCache);
		FloatPoint firstEdgeDirection = default;
		firstEdgeDirection.Subtract(in firstEdgeEnd, in firstEdgeStart);
		CompactLedgeSolver.TransformDirectionToOtherSpace(in firstEdgeDirection, firstEdgeCache, secondEdgeCache, ref FirstEdgeDirectionInSecondSpace);
		FirstEdgeCache = firstEdgeCache;
		SecondEdgeCache = secondEdgeCache;

		CompactLedgeSolver.CalculatePositionInOtherSpace(FirstEdge, firstEdgeCache, secondEdgeCache, ref FirstEdgePointsInSecondSpace[0]);
		CompactLedgeSolver.CalculatePositionInOtherSpace(FirstEdge.GetNext(), firstEdgeCache, secondEdgeCache, ref FirstEdgePointsInSecondSpace[1]);

		ref readonly FloatPoint secondEdgeStart = ref CompactLedgeSolver.GetObjectCoordinates(SecondEdge, secondEdgeCache);
		ref readonly FloatPoint secondEdgeEnd = ref CompactLedgeSolver.GetObjectCoordinates(SecondEdge.GetNext(), secondEdgeCache);
		SecondEdgePoints[0] = secondEdgeStart;
		SecondEdgePoints[1] = secondEdgeEnd;
		SecondEdgeDirection.Subtract(in secondEdgeEnd, in secondEdgeStart);

		EdgeDirectionsCrossProduct.CalculateCrossProduct(in FirstEdgeDirectionInSecondSpace, in SecondEdgeDirection);
	}

	public float CalculateSquaredDistance()
	{
		float crossProductSquaredLength = EdgeDirectionsCrossProduct.SquaredLength();
		if (crossProductSquaredLength > (NumericLimits.DoubleResolution * NumericLimits.DoubleResolution))
		{
			float firstEdgeHeight = EdgeDirectionsCrossProduct.DotProduct(in FirstEdgePointsInSecondSpace[0]);
			float secondEdgeHeight = EdgeDirectionsCrossProduct.DotProduct(in SecondEdgePoints[0]);
			return (firstEdgeHeight - secondEdgeHeight) * (firstEdgeHeight - secondEdgeHeight) / crossProductSquaredLength;
		}
		return CompactLedgeSolver.CalculatePointEdgeSquaredDistance(in FirstEdgePointsInSecondSpace[0], SecondEdge.GetCompactLedge(), SecondEdge);
	}
}
