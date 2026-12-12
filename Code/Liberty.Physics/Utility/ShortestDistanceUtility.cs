namespace Liberty.Physics.Utility;

internal static class ShortestDistanceUtility
{
	public static void FindClosestPointOnEdge(in FloatPoint point, in FloatPoint edgeStart, in FloatPoint edgeEnd, ref FloatPoint closest)
	{
		FloatPoint pointToStart = default; pointToStart.Set(in edgeStart);
		FloatPoint edgeDirection = default;
		pointToStart.Subtract(in point);
		edgeDirection.Subtract(in edgeEnd, in edgeStart);

		float fraction = -(pointToStart.DotProduct(in edgeDirection) / edgeDirection.DotProduct(in edgeDirection));

		if (fraction < 0.0f || fraction > 1.0f)
		{
			if (fraction < 0.0f)
			{
				fraction = 0.0f;
			}
			else
			{
				fraction = 1.0f;
			}
		}

		closest.AddMultiple(in edgeStart, in edgeDirection, fraction);
		return;
	}

	public static void FindClosestPointOnTriangle(in FloatPoint point, in FloatPoint firstVertex, in FloatPoint secondVertex, in FloatPoint thirdVertex, ref FloatPoint closest)
	{
		FloatPoint firstEdge = default, secondEdge = default, thirdEdge = default;
		firstEdge.AddMultiple(in secondVertex, in firstVertex, -1.0f);
		secondEdge.AddMultiple(in thirdVertex, in firstVertex, -1.0f);
		thirdEdge.AddMultiple(in thirdVertex, in secondVertex, -1.0f);

#pragma warning disable CS0162
		for (int pass = 0; pass < 1; pass++)
		{
			FloatPoint rayDirection = default; rayDirection.CalculateCrossProductAndNormalize(in secondEdge, in firstEdge);

			FloatPoint directionCrossSecondEdge = default; directionCrossSecondEdge.CalculateCrossProduct(in rayDirection, in secondEdge);
			float determinant = firstEdge.DotProduct(in directionCrossSecondEdge);

			if (determinant > -0.00001f && determinant < 0.00001f)
			{
				return;
			}

			float inverseDeterminant = 1.0f / determinant;
			FloatPoint vertexToPoint = default; vertexToPoint.AddMultiple(in point, in firstVertex, -1.0f);
			float secondVertexWeight = inverseDeterminant * vertexToPoint.DotProduct(in directionCrossSecondEdge);

			FloatPoint vertexToPointCrossFirstEdge = default; vertexToPointCrossFirstEdge.CalculateCrossProduct(in vertexToPoint, in firstEdge);
			float thirdVertexWeight = inverseDeterminant * rayDirection.DotProduct(in vertexToPointCrossFirstEdge);

			closest.SetMultiple(in firstVertex, 1.0f - secondVertexWeight - thirdVertexWeight);
			closest.AddMultiple(in secondVertex, secondVertexWeight);
			closest.AddMultiple(in thirdVertex, thirdVertexWeight);

			if (secondVertexWeight < 0.0f || secondVertexWeight > 1.0f)
				break;

			if (thirdVertexWeight < 0.0f || thirdVertexWeight > 1.0f)
				break;

			if (secondVertexWeight + thirdVertexWeight > 1.0f)
				break;

			return;
		}
#pragma warning restore CS0162

		{
			FloatPoint closestOnFirstEdge = default, closestOnSecondEdge = default, closestOnThirdEdge = default;

			FindClosestPointOnEdge(in closest, in firstVertex, in secondVertex, ref closestOnFirstEdge);
			FindClosestPointOnEdge(in closest, in firstVertex, in thirdVertex, ref closestOnSecondEdge);
			FindClosestPointOnEdge(in closest, in secondVertex, in thirdVertex, ref closestOnThirdEdge);

			FloatPoint offsetFromFirstEdge = default; offsetFromFirstEdge.AddMultiple(in closest, in closestOnFirstEdge, -1.0f);
			FloatPoint offsetFromSecondEdge = default; offsetFromSecondEdge.AddMultiple(in closest, in closestOnSecondEdge, -1.0f);
			FloatPoint offsetFromThirdEdge = default; offsetFromThirdEdge.AddMultiple(in closest, in closestOnThirdEdge, -1.0f);

			float squaredDistanceToFirstEdge = offsetFromFirstEdge.SquaredLength();
			float squaredDistanceToSecondEdge = offsetFromSecondEdge.SquaredLength();
			float squaredDistanceToThirdEdge = offsetFromThirdEdge.SquaredLength();

			if (squaredDistanceToFirstEdge <= squaredDistanceToSecondEdge && squaredDistanceToFirstEdge <= squaredDistanceToThirdEdge)
				closest.Set(in closestOnFirstEdge);
			else if (squaredDistanceToSecondEdge <= squaredDistanceToFirstEdge && squaredDistanceToSecondEdge <= squaredDistanceToThirdEdge)
				closest.Set(in closestOnSecondEdge);
			else if (squaredDistanceToThirdEdge <= squaredDistanceToFirstEdge && squaredDistanceToThirdEdge <= squaredDistanceToFirstEdge)
				closest.Set(in closestOnThirdEdge);
			else
				throw PhysicsLog.FatalError();
		}

		return;
	}
}
