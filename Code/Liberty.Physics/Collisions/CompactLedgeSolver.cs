using System;
using Liberty.Physics.SurfaceManagers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal static class CompactLedgeSolver
{
	public static ref readonly FloatPoint GetObjectCoordinates(CompactEdge edge, CompactLedge ledge)
	{
		int pointIndex = edge.GetStartPointIndex();
		return ref ledge.GetPoint(pointIndex);
	}

	public static ref readonly FloatPoint GetObjectCoordinates(CompactEdge edge, LedgePointCache pointCache)
	{
		int pointIndex = edge.GetStartPointIndex();
		return ref pointCache._compactLedge.GetPoint(pointIndex);
	}

	public static CompactEdge MinimizeOnOtherSide(CompactEdge edge, in FloatPoint partnerObjectSpacePosition)
	{
		CompactLedge ledge = edge.GetCompactLedge();

		int triangleCount = ledge.GetTriangleCount();
		byte[] visitedTriangles = new byte[triangleCount];

		int pierceIndex = edge.GetTriangle().GetPierceIndex();
		CompactTriangle piercedTriangle = ledge.GetTriangle(pierceIndex);

		CompactEdge triangleEdge = piercedTriangle.GetFirstEdge();

		while (true)
		{
			visitedTriangles[triangleEdge.GetTriangle().GetTriangleIndex()] = 1;

			UnscaledQrResult qrResult = default;
			CalculateUnscaledQrValuesInTriangleSpace(ledge, triangleEdge, in partnerObjectSpacePosition, ref qrResult);

			CompactEdge candidateEdge;
			int edgeIndex;
			bool moved = false;
			for (candidateEdge = triangleEdge, edgeIndex = 0; edgeIndex < 3; candidateEdge = candidateEdge.GetNext(), edgeIndex++)
			{
				if (qrResult.Checks[edgeIndex] > 0.0f) continue;
				int neighborTriangleIndex = candidateEdge.GetOpposite().GetTriangle().GetTriangleIndex();
				if (visitedTriangles[neighborTriangleIndex] != 0) continue;

				triangleEdge = candidateEdge.GetOpposite();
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

	public static void CalculateBoundingBox(CompactLedge ledge, ref FloatPoint minExtentsOut, ref FloatPoint maxExtentsOut)
	{
		CompactTriangle triangle = ledge.GetFirstTriangle();
		FloatPoint minExtents = default, maxExtents = default;

		{
			CompactEdge firstEdge = triangle.GetFirstEdge();
			ref readonly FloatPoint anyLedgePoint = ref GetObjectCoordinates(firstEdge, ledge);
			minExtents.Set(in anyLedgePoint);
			maxExtents.Set(in anyLedgePoint);
		}

		int triangleIndex = ledge.GetTriangleCount() - 1;
		for (; triangleIndex >= 0; triangleIndex--, triangle = triangle.GetNextTriangle())
		{
			int edgeIndex;
			CompactEdge edge;
			for (edgeIndex = 2, edge = triangle.GetFirstEdge();
				 edgeIndex >= 0;
				 edgeIndex--, edge = edge.GetNext())
			{
				ref readonly FloatPoint point = ref GetObjectCoordinates(edge, ledge);

				if (point.Coordinates[0] < minExtents.Coordinates[0])
				{
					minExtents.Coordinates[0] = point.Coordinates[0];
				}
				else if (point.Coordinates[0] > maxExtents.Coordinates[0])
					maxExtents.Coordinates[0] = point.Coordinates[0];

				if (point.Coordinates[1] < minExtents.Coordinates[1])
				{
					minExtents.Coordinates[1] = point.Coordinates[1];
				}
				else if (point.Coordinates[1] > maxExtents.Coordinates[1])
					maxExtents.Coordinates[1] = point.Coordinates[1];

				if (point.Coordinates[2] < minExtents.Coordinates[2])
				{
					minExtents.Coordinates[2] = point.Coordinates[2];
				}
				else if (point.Coordinates[2] > maxExtents.Coordinates[2])
					maxExtents.Coordinates[2] = point.Coordinates[2];
			}
		}
		minExtentsOut.Set(in minExtents);
		maxExtentsOut.Set(in maxExtents);
	}

	public static void GetAllLedges(CompactLedgeTreeNode node, BigVectorList<CompactLedge> ledgesOut)
	{
		if (node.IsTerminal())
		{
			CompactLedge ledge = node.GetCompactLedge();
			ledgesOut.Add(ledge);
		}
		else
		{
			CompactLedgeTreeNode leftSon = node.LeftSon();
			CompactLedgeTreeNode rightSon = node.RightSon();
			GetAllLedges(leftSon, ledgesOut);
			GetAllLedges(rightSon, ledgesOut);
		}
	}

	public static void GetAllLedges(CompactSurface surface, BigVectorList<CompactLedge> allLedgesOut)
	{
		GetAllLedges(surface.GetCompactLedgeTreeRoot(), allLedgesOut);
	}

	public static void CalculateRadiusToGivenCenter(CompactLedge ledge, in FloatPoint center,
		ref float radiusOut, ref float radiusDeviationOut)
	{
		float maxRadius = 0.0f;
		float maxDeviation = 0.0f;

		CompactTriangle triangle;
		int triangleIndex;
		for (triangleIndex = ledge.GetTriangleCount() - 1, triangle = ledge.GetFirstTriangle();
			 triangleIndex >= 0;
			 triangleIndex--, triangle = triangle.GetNextTriangle())
		{
			CompactEdge edge = triangle.GetFirstEdge();
			FloatPoint hesseNormal = default;
			CalculateObjectHesseNotNormalized(edge, ledge, ref hesseNormal);
			float inverseHesseNormalSquaredLength = 1.0f / hesseNormal.SquaredLength();

			int edgeIndex;
			for (edgeIndex = 0; edgeIndex < 3; edgeIndex++, edge = edge.GetNext())
			{
				FloatPoint relativePoint = default;
				ref readonly FloatPoint point = ref GetObjectCoordinates(edge, ledge);
				relativePoint.Subtract(in point, in center);
				{
					float squaredRadius = relativePoint.SquaredLength();
					if (squaredRadius > maxRadius) maxRadius = squaredRadius;
				}
				{
					FloatPoint crossProduct = default;
					crossProduct.CalculateCrossProduct(in relativePoint, in hesseNormal);
					float squaredDeviation = crossProduct.SquaredLength() * inverseHesseNormalSquaredLength;
					if (squaredDeviation > maxDeviation)
					{
						maxDeviation = squaredDeviation;
					}
				}
			}
		}
		maxRadius = MathF.Sqrt(maxRadius);
		if (maxRadius > radiusOut)
		{
			radiusOut = maxRadius;
		}

		{
			maxDeviation = MathF.Sqrt(maxDeviation);
			if (maxDeviation > radiusDeviationOut)
			{
				radiusDeviationOut = maxDeviation;
			}
		}
	}

	public static void CalculateRadiusToGivenCenter(CompactSurface surface, in FloatPoint center, ref float radiusOut, ref float radiusDeviationOut)
	{
		radiusOut = 0;
		radiusDeviationOut = 0;
		BigVectorList<CompactLedge> allLedges = new BigVectorList<CompactLedge>(1024);
		GetAllLedges(surface, allLedges);

		for (int ledgeIndex = allLedges.Count() - 1; ledgeIndex >= 0; ledgeIndex--)
		{
			CompactLedge ledge = allLedges.ElementAt(ledgeIndex);
			CalculateRadiusToGivenCenter(ledge, in center, ref radiusOut, ref radiusDeviationOut);
		}
	}

	public static void CalculatePositionInOtherSpace(CompactEdge pointEdge, LedgePointCache pointCache,
		LedgePointCache otherSpaceCache, ref FloatPoint result)
	{
		ref readonly FloatPoint objectPoint = ref GetObjectCoordinates(pointEdge, pointCache);
		FloatPoint worldPoint = default;
		pointCache.GetObjectCache().WorldFromObject.TransformPoint(in objectPoint, ref worldPoint);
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
		ref readonly FloatPoint edgeEnd = ref GetObjectCoordinates(edge.GetNext(), ledge);
		FloatPoint edgeDirection = default; edgeDirection.Subtract(in edgeEnd, in edgeStart);
		FloatPoint startOffset = default; startOffset.Subtract(in edgeStart, in objectPoint);
		FloatPoint endOffset = default; endOffset.Subtract(in edgeEnd, in objectPoint);
		float startCheck = -edgeDirection.DotProduct(in startOffset);
		float endCheck = edgeDirection.DotProduct(in endOffset);
		result.Checks[0] = startCheck;
		result.Checks[1] = endCheck;
	}

	public static void CalculateUnscaledQrValuesInTriangleSpace(CompactLedge ledge, CompactEdge triangleEdge, in FloatPoint objectPoint,
		ref UnscaledQrResult result)
	{
		int thisEdgeIndex = triangleEdge.GetEdgeIndex();

		CompactTriangle triangle = triangleEdge.GetTriangle();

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

		{
			CompactLedge secondLedge = input.SecondEdgeCache.GetCompactLedge();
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
		}
		{
			FixedArray2<FloatPoint> secondEdgePointsInFirstSpace = default;
			TransformPositionToOtherSpace(in input.SecondEdgePoints[0], input.SecondEdgeCache, input.FirstEdgeCache, ref secondEdgePointsInFirstSpace[0]);
			TransformPositionToOtherSpace(in input.SecondEdgePoints[1], input.SecondEdgeCache, input.FirstEdgeCache, ref secondEdgePointsInFirstSpace[1]);

			CompactLedge firstLedge = input.FirstEdgeCache.GetCompactLedge();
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
		}
		return ResultCode.Fault;
	}

	public static void CalculateObjectHesse(CompactEdge edge, CompactLedge ledge, ref FloatPoint hesseOut)
	{
		ref readonly FloatPoint startPoint = ref GetObjectCoordinates(edge, ledge);
		ref readonly FloatPoint nextPoint = ref GetObjectCoordinates(edge.GetNext(), ledge);
		ref readonly FloatPoint previousPoint = ref GetObjectCoordinates(edge.GetPrevious(), ledge);
		hesseOut.CalculateHesse(in startPoint, in previousPoint, in nextPoint);
		hesseOut.NormalizeHesse();
	}

	public static void CalculateObjectHesseNotNormalized(CompactEdge edge, CompactLedge ledge, ref FloatPoint normalOut)
	{
		ref readonly FloatPoint startPoint = ref GetObjectCoordinates(edge, ledge);
		ref readonly FloatPoint nextPoint = ref GetObjectCoordinates(edge.GetNext(), ledge);
		ref readonly FloatPoint previousPoint = ref GetObjectCoordinates(edge.GetPrevious(), ledge);
		normalOut.SetPerpendicularToThreePoints(in startPoint, in previousPoint, in nextPoint);
	}

	public static float CalculateEdgePointSquaredDistance(CompactLedge edgeLedge, CompactEdge edge, in FloatPoint objectPoint)
	{
		ref readonly FloatPoint edgeStart = ref GetObjectCoordinates(edge, edgeLedge);
		ref readonly FloatPoint edgeEnd = ref GetObjectCoordinates(edge.GetNext(), edgeLedge);
		FloatPoint areaNormal = default;
		areaNormal.SetPerpendicularToThreePoints(in edgeStart, in edgeEnd, in objectPoint);

		float inverseEdgeSquaredLength = 1.0f / edgeStart.SquaredDistanceTo(in edgeEnd);
		return areaNormal.SquaredLength() * inverseEdgeSquaredLength;
	}

	public static float CalculatePointFaceSquaredDistance(CompactLedge ledge, CompactTriangle triangle, in FloatPoint objectPoint)
	{
		CompactEdge edge = triangle.GetFirstEdge();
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
		return CalculatePointPointSquaredDistance(edgeLedge, edge.GetNext(), in pointInEdgeSpace);
	}

	public static void GetWorldCoordinates(CompactEdge edge, LedgePointCache pointCache, ref FloatPoint worldPointOut)
	{
		ref readonly FloatPoint objectPoint = ref GetObjectCoordinates(edge, pointCache);
		pointCache.GetObjectCache().TransformPositionToWorldCoords(in objectPoint, ref worldPointOut);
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
				return CalculatePointEdgeSquaredDistance(in edgeEdgeInput.FirstEdgePointsInSecondSpace[0], secondEdgeCache.GetCompactLedge(), secondEdge);
			}
			if (edgeEdgeResult.FirstEdgeChecks[1] <= 0.0f)
			{
				return CalculatePointEdgeSquaredDistance(in edgeEdgeInput.FirstEdgePointsInSecondSpace[1], secondEdgeCache.GetCompactLedge(), secondEdge);
			}
			return edgeEdgeInput.CalculateSquaredDistance();
		}
		if (!edgeEdgeResult.IsOutsideFirstEdge())
		{
			if (edgeEdgeResult.SecondEdgeChecks[0] <= 0.0f)
			{
				FloatPoint secondPointInFirstSpace = default;
				CalculatePositionInOtherSpace(secondEdge, secondEdgeCache, firstEdgeCache, ref secondPointInFirstSpace);
				return CalculatePointEdgeSquaredDistance(in secondPointInFirstSpace, firstEdgeCache.GetCompactLedge(), firstEdge);
			}
			if (edgeEdgeResult.SecondEdgeChecks[1] <= 0.0f)
			{
				FloatPoint secondPointInFirstSpace = default;
				CalculatePositionInOtherSpace(secondEdge.GetNext(), secondEdgeCache, firstEdgeCache, ref secondPointInFirstSpace);
				return CalculatePointEdgeSquaredDistance(in secondPointInFirstSpace, firstEdgeCache.GetCompactLedge(), firstEdge);
			}
			throw PhysicsLog.FatalError();
		}

		FixedArray2<CompactEdge> secondEdgePoints = default;
		secondEdgePoints[0] = secondEdge;
		secondEdgePoints[1] = secondEdge.GetNext();

		float minSquaredDistance = NumericLimits.DoubleMax;
		int pointIndex;
		for (pointIndex = 0; pointIndex <= 1; pointIndex++)
		{
			FloatPoint secondPointInFirstSpace = default;
			CalculatePositionInOtherSpace(secondEdgePoints[pointIndex], secondEdgeCache, firstEdgeCache, ref secondPointInFirstSpace);
			float secondPointSquaredDistance = CalculatePointEdgeSquaredDistance(in secondPointInFirstSpace, firstEdgeCache.GetCompactLedge(), firstEdge);
			if (secondPointSquaredDistance < minSquaredDistance)
			{
				minSquaredDistance = secondPointSquaredDistance;
			}
			float firstPointSquaredDistance = CalculatePointEdgeSquaredDistance(in edgeEdgeInput.FirstEdgePointsInSecondSpace[pointIndex], secondEdgeCache.GetCompactLedge(), secondEdge);
			if (firstPointSquaredDistance < minSquaredDistance)
			{
				minSquaredDistance = firstPointSquaredDistance;
			}
		}
		return minSquaredDistance;
	}
}
