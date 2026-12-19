using System.Diagnostics;
using System;
using Liberty.Physics.SurfaceManagers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal static class CompactLedgeSolver
{
	public static ref readonly FloatPoint GetObjectCoordinates(CompactEdge edge, CompactLedge ledge)
	{
		int pointIndex = edge.StartPointIndex;
		return ref ledge.GetPoint(pointIndex);
	}

	public static ref readonly FloatPoint GetObjectCoordinates(CompactEdge edge, LedgePointCache pointCache)
	{
		int pointIndex = edge.StartPointIndex;
		return ref pointCache.CompactLedge.GetPoint(pointIndex);
	}

	public static CompactEdge MinimizeOnOtherSide(CompactEdge edge, in FloatPoint partnerObjectSpacePosition)
	{
		CompactLedge ledge = edge.CompactLedge;

		int triangleCount = ledge.TriangleCount;
		byte[] visitedTriangles = new byte[triangleCount];

		int pierceIndex = edge.Triangle.PierceIndex;
		CompactTriangle piercedTriangle = ledge.GetTriangle(pierceIndex);

		CompactEdge triangleEdge = piercedTriangle.FirstEdge;

		while (true)
		{
			visitedTriangles[triangleEdge.Triangle.TriangleIndex] = 1;

			UnscaledQrResult qrResult = default;
			CalculateUnscaledQrValuesInTriangleSpace(ledge, triangleEdge, in partnerObjectSpacePosition, ref qrResult);

			CompactEdge candidateEdge;
			int edgeIndex;
			bool moved = false;
			for (candidateEdge = triangleEdge, edgeIndex = 0; edgeIndex < 3; candidateEdge = candidateEdge.Next, edgeIndex++)
			{
				if (qrResult.Checks[edgeIndex] > 0.0f) continue;
				int neighborTriangleIndex = candidateEdge.Opposite.Triangle.TriangleIndex;
				if (visitedTriangles[neighborTriangleIndex] != 0) continue;

				triangleEdge = candidateEdge.Opposite;
				moved = true;
				break;
			}
			if (!moved)
			{
				break;
			}
		}
		return triangleEdge;
	}

	internal static readonly int[] s_qrCheckIndexTable = { 0, 2, 1, 0, 2 };

	internal const float ParallelCheckOffset = 0.001f;
	internal const float ParallelFineCheckOffset = 0.000001f;

	public static void CalculatePositionInOtherSpace(CompactEdge pointEdge, LedgePointCache pointCache,
		LedgePointCache otherSpaceCache, ref FloatPoint result)
	{
		ref readonly FloatPoint objectPoint = ref GetObjectCoordinates(pointEdge, pointCache);
		FloatPoint worldPoint = default;
		pointCache.CacheObject.WorldFromObject.TransformPoint(in objectPoint, ref worldPoint);
		otherSpaceCache.CacheObject.WorldFromObject.InverseTransformPoint(in worldPoint, ref result);
	}

	public static void TransformDirectionToOtherSpace(in FloatPoint directionInObjectSpace, LedgePointCache directionCache,
		LedgePointCache otherSpaceCache, ref FloatPoint result)
	{
		FloatPoint worldDirection = default;
		directionCache.CacheObject.WorldFromObject.TransformVector(in directionInObjectSpace, ref worldDirection);
		otherSpaceCache.CacheObject.WorldFromObject.InverseTransformVector(in worldDirection, ref result);
	}

	public static void TransformPositionToOtherSpace(in FloatPoint positionInObjectSpace, LedgePointCache positionCache,
		LedgePointCache otherSpaceCache, ref FloatPoint result)
	{
		FloatPoint worldPosition = default;
		FloatPoint objectPosition = default; objectPosition.Set(in positionInObjectSpace);
		positionCache.CacheObject.WorldFromObject.TransformPoint(in objectPosition, ref worldPosition);
		otherSpaceCache.CacheObject.WorldFromObject.InverseTransformPoint(in worldPosition, ref result);
	}

	public static void CalculateUnscaledSValuesInEdgeSpace(CompactLedge ledge, CompactEdge edge, in FloatPoint objectPoint, ref UnscaledSValueResult result)
	{
		ref readonly FloatPoint edgeStart = ref GetObjectCoordinates(edge, ledge);
		ref readonly FloatPoint edgeEnd = ref GetObjectCoordinates(edge.Next, ledge);
		FloatPoint edgeDirection = edgeEnd - edgeStart;
		FloatPoint startOffset = edgeStart - objectPoint;
		FloatPoint endOffset = edgeEnd - objectPoint;
		float startCheck = -edgeDirection.DotProduct(in startOffset);
		float endCheck = edgeDirection.DotProduct(in endOffset);
		result.Checks[0] = startCheck;
		result.Checks[1] = endCheck;
	}

	public static void CalculateUnscaledQrValuesInTriangleSpace(CompactLedge ledge, CompactEdge triangleEdge, in FloatPoint objectPoint,
		ref UnscaledQrResult result)
	{
		int thisEdgeIndex = triangleEdge.EdgeIndex;

		CompactTriangle triangle = triangleEdge.Triangle;

		ref readonly FloatPoint corner = ref GetObjectCoordinates(triangle.GetEdge(0), ledge);
		ref readonly FloatPoint nextCorner = ref GetObjectCoordinates(triangle.GetEdge(1), ledge);
		ref readonly FloatPoint previousCorner = ref GetObjectCoordinates(triangle.GetEdge(2), ledge);

		FloatPoint secondEdge = default, firstEdge = default, pointOffset = default;
		firstEdge.Subtract(in corner, in nextCorner);
		secondEdge.Subtract(in previousCorner, in nextCorner);

		float firstEdgeSquaredLength = firstEdge.SquaredLength();
		float secondEdgeSquaredLength = secondEdge.SquaredLength();

		pointOffset.Subtract(in objectPoint, in nextCorner);

		float edgesDotProduct = secondEdge.DotProduct(in firstEdge);

		float squaredLengthsProduct = firstEdgeSquaredLength * secondEdgeSquaredLength;
		float squaredDotProduct = edgesDotProduct * edgesDotProduct;
		float determinant = (squaredLengthsProduct - squaredDotProduct);

		float offsetDotFirstEdge = pointOffset.DotProduct(in firstEdge);
		float offsetDotSecondEdge = pointOffset.DotProduct(in secondEdge);

		float firstEdgeCoordinate = (secondEdgeSquaredLength * offsetDotFirstEdge - offsetDotSecondEdge * edgesDotProduct);
		float secondEdgeCoordinate = (firstEdgeSquaredLength * offsetDotSecondEdge - offsetDotFirstEdge * edgesDotProduct);

		result.Checks[s_qrCheckIndexTable[thisEdgeIndex]] = secondEdgeCoordinate;
		result.Checks[s_qrCheckIndexTable[thisEdgeIndex + 1]] = determinant - firstEdgeCoordinate - secondEdgeCoordinate;
		result.Checks[s_qrCheckIndexTable[thisEdgeIndex + 2]] = firstEdgeCoordinate;
	}

	public static ResultCode CalculateUnscaledEdgeEdgeValues(EdgeEdgeInput input, ref UnscaledEdgeEdgeResult result)
	{
		ref readonly FloatPoint normal = ref input.EdgeDirectionsCrossProduct;
		float normalSquaredLength = normal.SquaredLength();

		if (normalSquaredLength > (NumericLimits.DoubleResolution * NumericLimits.DoubleResolution * NumericLimits.MaxObjectSize * NumericLimits.MaxObjectSize))
		{
			FloatPoint firstEdgePlane = default;
			FloatPoint secondEdgePlane = default;
			firstEdgePlane.CalculateCrossProduct(in input.FirstEdgeDirectionInSecondSpace, in normal);
			secondEdgePlane.CalculateCrossProduct(in input.SecondEdgeDirection, in normal);

			float startHeight, endHeight, otherPlaneHeight, heightDifference;
			startHeight = firstEdgePlane.DotProduct(in input.SecondEdgePoints[0]);
			endHeight = firstEdgePlane.DotProduct(in input.SecondEdgePoints[1]);
			otherPlaneHeight = firstEdgePlane.DotProduct(in input.FirstEdgePointsInSecondSpace[0]);
			heightDifference = startHeight - endHeight;
			result.SecondEdgeChecks[0] = (startHeight - otherPlaneHeight) * heightDifference;
			result.SecondEdgeChecks[1] = (otherPlaneHeight - endHeight) * heightDifference;

			startHeight = secondEdgePlane.DotProduct(in input.FirstEdgePointsInSecondSpace[0]);
			endHeight = secondEdgePlane.DotProduct(in input.FirstEdgePointsInSecondSpace[1]);
			otherPlaneHeight = secondEdgePlane.DotProduct(in input.SecondEdgePoints[0]);
			heightDifference = startHeight - endHeight;
			result.FirstEdgeChecks[0] = (startHeight - otherPlaneHeight) * heightDifference;
			result.FirstEdgeChecks[1] = (otherPlaneHeight - endHeight) * heightDifference;

			return ResultCode.Success;
		}

		float minSquaredDistance = NumericLimits.DoubleMax;
		ReadOnlySpan<float> checkPositions = [ -1.0f, 0.5f, 2.0f, 0.0f, 1.0f,
			0 - ParallelCheckOffset, 0 + ParallelCheckOffset, 1 - ParallelCheckOffset, 1 + ParallelCheckOffset,
			0 - ParallelFineCheckOffset, 0 + ParallelFineCheckOffset, 1 - ParallelFineCheckOffset, 1 + ParallelFineCheckOffset
		];

		CompactLedge secondLedge = input.SecondEdgeCache.CompactLedge;
		for (int positionIndex = 0; positionIndex < 11; positionIndex++)
		{
			float position = checkPositions[positionIndex];
			FloatPoint firstEdgePoint = default; firstEdgePoint.SetInterpolate(in input.FirstEdgePointsInSecondSpace[0], in input.FirstEdgePointsInSecondSpace[1], position);
			float squaredDistance = CalculateEdgePointSquaredDistance(secondLedge, input.SecondEdge, in firstEdgePoint);
			if (squaredDistance < minSquaredDistance)
			{
				minSquaredDistance = squaredDistance;
				result.FirstEdgeChecks[0] = position;
				result.FirstEdgeChecks[1] = 1.0f - position;

				UnscaledSValueResult sValues = default;
				CalculateUnscaledSValuesInEdgeSpace(secondLedge, input.SecondEdge, in firstEdgePoint, ref sValues);
				result.SecondEdgeChecks[0] = sValues.Checks[0];
				result.SecondEdgeChecks[1] = sValues.Checks[1];
			}
		}
		FixedArray2<FloatPoint> secondEdgePointsInFirstSpace = default;
		TransformPositionToOtherSpace(in input.SecondEdgePoints[0], input.SecondEdgeCache, input.FirstEdgeCache, ref secondEdgePointsInFirstSpace[0]);
		TransformPositionToOtherSpace(in input.SecondEdgePoints[1], input.SecondEdgeCache, input.FirstEdgeCache, ref secondEdgePointsInFirstSpace[1]);

		CompactLedge firstLedge = input.FirstEdgeCache.CompactLedge;
		for (int positionIndex = 0; positionIndex < 9; positionIndex++)
		{
			float position = checkPositions[positionIndex];
			FloatPoint secondEdgePoint = default; secondEdgePoint.SetInterpolate(in secondEdgePointsInFirstSpace[0], in secondEdgePointsInFirstSpace[1], position);
			float squaredDistance = CalculateEdgePointSquaredDistance(firstLedge, input.FirstEdge, in secondEdgePoint);
			if (squaredDistance < minSquaredDistance)
			{
				minSquaredDistance = squaredDistance;
				result.SecondEdgeChecks[0] = position;
				result.SecondEdgeChecks[1] = 1.0f - position;

				UnscaledSValueResult sValues = default;
				CalculateUnscaledSValuesInEdgeSpace(firstLedge, input.FirstEdge, in secondEdgePoint, ref sValues);
				result.FirstEdgeChecks[0] = sValues.Checks[0];
				result.FirstEdgeChecks[1] = sValues.Checks[1];
			}
		}
		return ResultCode.Fault;
	}

	public static void CalculateObjectHesse(CompactEdge edge, CompactLedge ledge, ref FloatPoint hesseOut)
	{
		ref readonly FloatPoint startPoint = ref GetObjectCoordinates(edge, ledge);
		ref readonly FloatPoint nextPoint = ref GetObjectCoordinates(edge.Next, ledge);
		ref readonly FloatPoint previousPoint = ref GetObjectCoordinates(edge.Previous, ledge);
		hesseOut.CalculateHesse(in startPoint, in previousPoint, in nextPoint);
		hesseOut.NormalizeHesse();
	}

	public static void CalculateObjectHesseNotNormalized(CompactEdge edge, CompactLedge ledge, ref FloatPoint normalOut)
	{
		ref readonly FloatPoint startPoint = ref GetObjectCoordinates(edge, ledge);
		ref readonly FloatPoint nextPoint = ref GetObjectCoordinates(edge.Next, ledge);
		ref readonly FloatPoint previousPoint = ref GetObjectCoordinates(edge.Previous, ledge);
		normalOut.SetPerpendicularToThreePoints(in startPoint, in previousPoint, in nextPoint);
	}

	public static float CalculateEdgePointSquaredDistance(CompactLedge edgeLedge, CompactEdge edge, in FloatPoint objectPoint)
	{
		ref readonly FloatPoint edgeStart = ref GetObjectCoordinates(edge, edgeLedge);
		ref readonly FloatPoint edgeEnd = ref GetObjectCoordinates(edge.Next, edgeLedge);
		FloatPoint areaNormal = default;
		areaNormal.SetPerpendicularToThreePoints(in edgeStart, in edgeEnd, in objectPoint);

		float inverseEdgeSquaredLength = 1.0f / edgeStart.SquaredDistanceTo(in edgeEnd);
		return areaNormal.SquaredLength() * inverseEdgeSquaredLength;
	}

	public static float CalculatePointFaceSquaredDistance(CompactLedge ledge, CompactTriangle triangle, in FloatPoint objectPoint)
	{
		CompactEdge edge = triangle.FirstEdge;
		UnscaledQrResult qrResult = default;
		CalculateUnscaledQrValuesInTriangleSpace(ledge, edge, in objectPoint, ref qrResult);

		if (!qrResult.IsOutside())
		{
			FloatPoint normal = default;
			ref readonly FloatPoint startPoint = ref GetObjectCoordinates(edge, ledge);
			CalculateObjectHesseNotNormalized(edge, ledge, ref normal);
			float inverseNormalSquaredLength = 1.0f / normal.SquaredLength();
			float planeDistance = normal.DotProduct(in objectPoint) - normal.DotProduct(in startPoint);
			return planeDistance * planeDistance * inverseNormalSquaredLength;
		}
		float minSquaredDistance = NumericLimits.DoubleMax;
		for (int edgeIndex = 2; edgeIndex >= 0; edgeIndex--)
		{
			edge = triangle.GetEdge(edgeIndex);
			UnscaledSValueResult sValues = default;
			CalculateUnscaledSValuesInEdgeSpace(ledge, edge, in objectPoint, ref sValues);
			if (sValues.Checks[0] < 0)
			{
				ref readonly FloatPoint edgeStart = ref GetObjectCoordinates(edge, ledge);
				float cornerSquaredDistance = objectPoint.SquaredDistanceTo(in edgeStart);
				if (cornerSquaredDistance < minSquaredDistance) minSquaredDistance = cornerSquaredDistance;
				continue;
			}
			if (sValues.Checks[1] < 0) continue;
			float edgeSquaredDistance = CalculateEdgePointSquaredDistance(ledge, edge, in objectPoint);
			if (edgeSquaredDistance < minSquaredDistance) minSquaredDistance = edgeSquaredDistance;
		}
		return minSquaredDistance;
	}

	public static float CalculatePointPointSquaredDistance(CompactLedge pointLedge, CompactEdge pointEdge, in FloatPoint otherPoint)
	{
		ref readonly FloatPoint objectPoint = ref GetObjectCoordinates(pointEdge, pointLedge);
		return otherPoint.SquaredDistanceTo(in objectPoint);
	}

	public static float CalculatePointEdgeSquaredDistance(in FloatPoint pointInEdgeSpace, CompactLedge edgeLedge, CompactEdge edge)
	{
		UnscaledSValueResult sValues = default;
		CalculateUnscaledSValuesInEdgeSpace(edgeLedge, edge, in pointInEdgeSpace, ref sValues);

		if (!sValues.IsOutside())
		{
			return CalculateEdgePointSquaredDistance(edgeLedge, edge, in pointInEdgeSpace);
		}

		if (sValues.Checks[0] < 0.0f)
		{
			return CalculatePointPointSquaredDistance(edgeLedge, edge, in pointInEdgeSpace);
		}
		return CalculatePointPointSquaredDistance(edgeLedge, edge.Next, in pointInEdgeSpace);
	}

	public static void GetWorldCoordinates(CompactEdge edge, LedgePointCache pointCache, ref FloatPoint worldPointOut)
	{
		ref readonly FloatPoint objectPoint = ref GetObjectCoordinates(edge, pointCache);
		pointCache.CacheObject.TransformPositionToWorldCoords(in objectPoint, ref worldPointOut);
	}

	public static float CalculateEdgeEdgeSquaredDistance(CompactEdge firstEdge, CompactEdge secondEdge, LedgePointCache firstEdgeCache, LedgePointCache secondEdgeCache)
	{
		EdgeEdgeInput edgeEdgeInput = new EdgeEdgeInput(firstEdge, secondEdge, firstEdgeCache, secondEdgeCache);
		UnscaledEdgeEdgeResult edgeEdgeResult = default;
		CalculateUnscaledEdgeEdgeValues(edgeEdgeInput, ref edgeEdgeResult);

		if (!edgeEdgeResult.IsOutsideSecondEdge())
		{
			if (edgeEdgeResult.FirstEdgeChecks[0] <= 0.0f)
			{
				return CalculatePointEdgeSquaredDistance(in edgeEdgeInput.FirstEdgePointsInSecondSpace[0], secondEdgeCache.CompactLedge, secondEdge);
			}
			if (edgeEdgeResult.FirstEdgeChecks[1] <= 0.0f)
			{
				return CalculatePointEdgeSquaredDistance(in edgeEdgeInput.FirstEdgePointsInSecondSpace[1], secondEdgeCache.CompactLedge, secondEdge);
			}
			return edgeEdgeInput.CalculateSquaredDistance();
		}
		if (!edgeEdgeResult.IsOutsideFirstEdge())
		{
			if (edgeEdgeResult.SecondEdgeChecks[0] <= 0.0f)
			{
				FloatPoint secondPointInFirstSpace = default;
				CalculatePositionInOtherSpace(secondEdge, secondEdgeCache, firstEdgeCache, ref secondPointInFirstSpace);
				return CalculatePointEdgeSquaredDistance(in secondPointInFirstSpace, firstEdgeCache.CompactLedge, firstEdge);
			}
			if (edgeEdgeResult.SecondEdgeChecks[1] <= 0.0f)
			{
				FloatPoint secondPointInFirstSpace = default;
				CalculatePositionInOtherSpace(secondEdge.Next, secondEdgeCache, firstEdgeCache, ref secondPointInFirstSpace);
				return CalculatePointEdgeSquaredDistance(in secondPointInFirstSpace, firstEdgeCache.CompactLedge, firstEdge);
			}
			throw new UnreachableException();
		}

		FixedArray2<CompactEdge> secondEdgePoints = default;
		secondEdgePoints[0] = secondEdge;
		secondEdgePoints[1] = secondEdge.Next;

		float minSquaredDistance = NumericLimits.DoubleMax;
		int pointIndex;
		for (pointIndex = 0; pointIndex <= 1; pointIndex++)
		{
			FloatPoint secondPointInFirstSpace = default;
			CalculatePositionInOtherSpace(secondEdgePoints[pointIndex], secondEdgeCache, firstEdgeCache, ref secondPointInFirstSpace);
			float secondPointSquaredDistance = CalculatePointEdgeSquaredDistance(in secondPointInFirstSpace, firstEdgeCache.CompactLedge, firstEdge);
			if (secondPointSquaredDistance < minSquaredDistance)
			{
				minSquaredDistance = secondPointSquaredDistance;
			}
			float firstPointSquaredDistance = CalculatePointEdgeSquaredDistance(in edgeEdgeInput.FirstEdgePointsInSecondSpace[pointIndex], secondEdgeCache.CompactLedge, secondEdge);
			if (firstPointSquaredDistance < minSquaredDistance)
			{
				minSquaredDistance = firstPointSquaredDistance;
			}
		}
		return minSquaredDistance;
	}
}
