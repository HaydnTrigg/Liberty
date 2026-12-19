using System.Diagnostics;
using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class MinDistanceMinimizer
{
	public const int MaxLoopEntries = 256;

	protected void SwapSynapses() => TargetMinDistance.SynapsesSwapped = !TargetMinDistance.SynapsesSwapped;

	protected void SortSynapses(Synapse firstSynapse)
	{
		if (firstSynapse != TargetMinDistance.GetSortedSynapse(0)) SwapSynapses();
	}

	public MinDistance TargetMinDistance;
	public int StepsBeforeLoopCheck;

	public FloatPoint OppositePositionInBacksideSpace;

	private static readonly MinimizerLoopEntry[] s_loopEntries = new MinimizerLoopEntry[MaxLoopEntries];
	public int LoopEntryCount;

	public MinDistanceMinimizer(MinDistance minDistance)
	{
		TargetMinDistance = minDistance;
		LoopEntryCount = 0;
		StepsBeforeLoopCheck = MinDistanceSettings.MaxMinimizeStepsBeforeLoopCheck;
	}

	public MinDistanceRecalculationType Minimize() =>
		(TargetMinDistance.GetSortedSynapse(0).Status, TargetMinDistance.GetSortedSynapse(1).Status) switch
		{
			(SynapsePolygonStatus.Point, SynapsePolygonStatus.Point or SynapsePolygonStatus.Edge or SynapsePolygonStatus.Triangle) or
				(SynapsePolygonStatus.Edge, SynapsePolygonStatus.Edge) or (SynapsePolygonStatus.Triangle, SynapsePolygonStatus.Triangle) => MinimizePolygonPolygon(this),
			(SynapsePolygonStatus.Edge or SynapsePolygonStatus.Triangle, SynapsePolygonStatus.Point) => MinimizeSwappedPolygonPolygon(this),
			(SynapsePolygonStatus.Ball, SynapsePolygonStatus.Point or SynapsePolygonStatus.Edge or SynapsePolygonStatus.Triangle) => MinimizeBallPolygon(this),
			(SynapsePolygonStatus.Ball, SynapsePolygonStatus.Ball) => MinimizeBallBall(this),
			_ => throw new UnreachableException(),
		};

	protected bool CheckForLoop(SynapsePolygonStatus firstStatus, CompactEdge? firstEdge,
		SynapsePolygonStatus secondStatus, CompactEdge secondEdge)
	{
		for (int entryIndex = LoopEntryCount - 1; entryIndex >= 0; entryIndex--)
		{
			ref MinimizerLoopEntry entry = ref s_loopEntries[entryIndex];
			if ((entry.FirstEdge == firstEdge && entry.FirstStatus == firstStatus && entry.SecondEdge == secondEdge && entry.SecondStatus == secondStatus) ||
				(entry.FirstEdge == secondEdge && entry.FirstStatus == secondStatus && entry.SecondEdge == firstEdge && entry.SecondStatus == firstStatus))
			{
				return true;
			}
		}
		if (LoopEntryCount >= MaxLoopEntries)
		{
			return true;
		}
		s_loopEntries[LoopEntryCount].FirstEdge = firstEdge;
		s_loopEntries[LoopEntryCount].FirstStatus = firstStatus;
		s_loopEntries[LoopEntryCount].SecondEdge = secondEdge;
		s_loopEntries[LoopEntryCount].SecondStatus = secondStatus;
		LoopEntryCount++;
		return false;
	}

	public void PierceMinDistance()
	{
		RealSynapse piercingSynapse;
		RealSynapse otherSynapse = TargetMinDistance.GetSortedSynapse(0);
		if (otherSynapse.Status != SynapsePolygonStatus.Backside)
		{
			piercingSynapse = TargetMinDistance.GetSortedSynapse(1);
		}
		else
		{
			piercingSynapse = otherSynapse;
			otherSynapse = TargetMinDistance.GetSortedSynapse(1);
		}

		ref FloatPoint otherPositionInPiercedSpace = ref OppositePositionInBacksideSpace;

		CompactEdge piercingEdge = piercingSynapse.Edge;
		CompactEdge piercedTriangle;

		piercedTriangle = CompactLedgeSolver.MinimizeOnOtherSide(piercingEdge, in otherPositionInPiercedSpace);

		piercingSynapse.UpdateSynapse(piercedTriangle, SynapsePolygonStatus.Triangle);
	}

	protected MinDistanceRecalculationType MinimizeFaceFace(CompactEdge firstTriangle, CompactEdge secondTriangle, LedgePointCache firstCache, LedgePointCache secondCache)
	{
		float minSquaredDistance = NumericLimits.DoubleMax;

		CompactEdge firstPoint, secondPoint;
		int firstPointIndex, secondPointIndex;
		for (firstPoint = firstTriangle, firstPointIndex = 0; firstPointIndex < 3; firstPoint = firstPoint.Next, firstPointIndex++)
		{
			for (secondPoint = secondTriangle, secondPointIndex = 0; secondPointIndex < 3; secondPoint = secondPoint.Next, secondPointIndex++)
			{
				FloatPoint secondPointWorld = default; CompactLedgeSolver.GetWorldCoordinates(secondPoint, secondCache, ref secondPointWorld);
				FloatPoint firstPointWorld = default; CompactLedgeSolver.GetWorldCoordinates(firstPoint, firstCache, ref firstPointWorld);
				float squaredDistance = firstPointWorld.SquaredDistanceTo(in secondPointWorld);
				if (squaredDistance < minSquaredDistance)
				{
					firstCache.Synapse.UpdateSynapse(firstPoint, SynapsePolygonStatus.Point);
					secondCache.Synapse.UpdateSynapse(secondPoint, SynapsePolygonStatus.Point);
					minSquaredDistance = squaredDistance;
				}
			}
		}

		FixedArray2<LedgePointCache> caches = default; caches[0] = firstCache; caches[1] = secondCache;
		FixedArray2<LedgePointCache> partnerCaches = default; partnerCaches[0] = secondCache; partnerCaches[1] = firstCache;
		FixedArray2<CompactEdge> triangles = default; triangles[0] = firstTriangle; triangles[1] = secondTriangle;
		FixedArray2<CompactEdge> partnerTriangles = default; partnerTriangles[0] = secondTriangle; partnerTriangles[1] = firstTriangle;
		for (int sideIndex = 0; sideIndex < 2; sideIndex++)
		{
			CompactEdge point;
			CompactEdge face = partnerTriangles[sideIndex];
			int pointIndex;
			FloatPoint faceHesse = default;
			CompactLedgeSolver.CalculateObjectHesse(face, partnerCaches[sideIndex].CompactLedge, ref faceHesse);

			for (point = triangles[sideIndex], pointIndex = 0; pointIndex < 3; point = point.Next, pointIndex++)
			{
				FloatPoint pointInFaceSpace = default;
				CompactLedgeSolver.CalculatePositionInOtherSpace(point, caches[sideIndex], partnerCaches[sideIndex], ref pointInFaceSpace);
				UnscaledQrResult qrResult = default;
				CompactLedgeSolver.CalculateUnscaledQrValuesInTriangleSpace(partnerCaches[sideIndex].CompactLedge, face, in pointInFaceSpace, ref qrResult);
				if (!qrResult.IsOutside())
				{
					float squaredDistance = faceHesse.GetDistance(in pointInFaceSpace);
					squaredDistance *= squaredDistance;
					if (squaredDistance * (1 + NumericLimits.DoubleResolution) < minSquaredDistance)
					{
						caches[sideIndex].Synapse.UpdateSynapse(point, SynapsePolygonStatus.Point);
						partnerCaches[sideIndex].Synapse.UpdateSynapse(face, SynapsePolygonStatus.Triangle);
						minSquaredDistance = squaredDistance;
					}
				}
			}
		}

		for (int sideIndex = 0; sideIndex < 2; sideIndex++)
		{
			CompactEdge edge, point;
			int edgeIndex, pointIndex;
			for (point = partnerTriangles[sideIndex], pointIndex = 0; pointIndex < 3; point = point.Next, pointIndex++)
			{
				FloatPoint pointInEdgeSpace = default;
				CompactLedgeSolver.CalculatePositionInOtherSpace(point, partnerCaches[sideIndex], caches[sideIndex], ref pointInEdgeSpace);

				for (edge = triangles[sideIndex], edgeIndex = 0; edgeIndex < 3; edge = edge.Next, edgeIndex++)
				{
					UnscaledSValueResult sValueResult = default;
					CompactLedgeSolver.CalculateUnscaledSValuesInEdgeSpace(caches[sideIndex].CompactLedge, edge, in pointInEdgeSpace, ref sValueResult);
					if (sValueResult.IsOutside()) continue;
					float squaredDistance = CompactLedgeSolver.CalculateEdgePointSquaredDistance(caches[sideIndex].CompactLedge, edge, in pointInEdgeSpace);
					if (squaredDistance * (1 + NumericLimits.DoubleResolution) < minSquaredDistance)
					{
						caches[sideIndex].Synapse.UpdateSynapse(edge, SynapsePolygonStatus.Edge);
						partnerCaches[sideIndex].Synapse.UpdateSynapse(point, SynapsePolygonStatus.Point);
						minSquaredDistance = squaredDistance;
					}
				}
			}
		}
		CompactEdge firstEdge, secondEdge;
		int firstEdgeIndex, secondEdgeIndex;
		for (firstEdge = firstTriangle, firstEdgeIndex = 0; firstEdgeIndex < 3; firstEdge = firstEdge.Next, firstEdgeIndex++)
		{
			for (secondEdge = secondTriangle, secondEdgeIndex = 0; secondEdgeIndex < 3; secondEdge = secondEdge.Next, secondEdgeIndex++)
			{
				EdgeEdgeInput edgeEdgeInput = new EdgeEdgeInput(firstEdge, secondEdge, firstCache, secondCache);
				UnscaledEdgeEdgeResult edgeEdgeResult = default;
				CompactLedgeSolver.CalculateUnscaledEdgeEdgeValues(edgeEdgeInput, ref edgeEdgeResult);
				if (edgeEdgeResult.IsOutsideFirstEdge()) continue;
				if (edgeEdgeResult.IsOutsideSecondEdge()) continue;

				float squaredDistance = edgeEdgeInput.CalculateSquaredDistance();
				if (squaredDistance * (1 + NumericLimits.DoubleResolution) < minSquaredDistance)
				{
					firstCache.Synapse.UpdateSynapse(firstEdge, SynapsePolygonStatus.Edge);
					secondCache.Synapse.UpdateSynapse(secondEdge, SynapsePolygonStatus.Edge);
					minSquaredDistance = squaredDistance;
				}
			}
		}

		RealSynapse firstSynapse, secondSynapse, swapSynapse;
		firstSynapse = firstCache.Synapse;
		secondSynapse = secondCache.Synapse;
		LedgePointCache orderedFirstCache, orderedSecondCache;

		orderedFirstCache = firstCache;
		orderedSecondCache = secondCache;

		if ((secondSynapse.Status == SynapsePolygonStatus.Point) && (firstSynapse.Status != SynapsePolygonStatus.Point))
		{
			swapSynapse = firstSynapse; firstSynapse = secondSynapse; secondSynapse = swapSynapse;
			orderedFirstCache = secondCache;
			orderedSecondCache = firstCache;
		}

		SortSynapses(orderedFirstCache.Synapse);

		CompactEdge firstSynapseEdge = firstSynapse.Edge;
		CompactEdge secondSynapseEdge = secondSynapse.Edge;

		return (firstSynapse.Status, secondSynapse.Status) switch
		{
			(SynapsePolygonStatus.Point, SynapsePolygonStatus.Point) => MinimizePointPoint(firstSynapseEdge, secondSynapseEdge, orderedFirstCache, orderedSecondCache),
			(SynapsePolygonStatus.Point, SynapsePolygonStatus.Edge) => MinimizePointEdge(firstSynapseEdge, secondSynapseEdge, orderedFirstCache, orderedSecondCache),
			(SynapsePolygonStatus.Point, SynapsePolygonStatus.Triangle) => MinimizePointFace(firstSynapseEdge, secondSynapseEdge, orderedFirstCache, orderedSecondCache),
			(SynapsePolygonStatus.Edge, SynapsePolygonStatus.Edge) => MinimizeEdgeEdge(firstSynapseEdge, secondSynapseEdge, orderedFirstCache, orderedSecondCache),
			_ => throw new UnreachableException(),
		};
	}

	protected static MinDistanceRecalculationType MinimizePolygonPolygon(MinDistanceMinimizer minimizer)
	{
		RealSynapse firstSynapse, secondSynapse;

		firstSynapse = minimizer.TargetMinDistance.GetSortedSynapse(0);
		secondSynapse = minimizer.TargetMinDistance.GetSortedSynapse(1);

		Polygon firstPolygon = firstSynapse.LinkedObject.ToPolygon();
		Polygon secondPolygon = secondSynapse.LinkedObject.ToPolygon();

		CompactEdge firstEdge = firstSynapse.Edge;
		CompactEdge secondEdge = secondSynapse.Edge;

		LedgePointCache firstCache = new LedgePointCache(firstPolygon, firstEdge.CompactLedge);
		LedgePointCache secondCache = new LedgePointCache(secondPolygon, secondEdge.CompactLedge);

		firstCache.Synapse = firstSynapse;
		secondCache.Synapse = secondSynapse;

		MinDistanceRecalculationType result = (firstSynapse.Status, secondSynapse.Status) switch
		{
			(SynapsePolygonStatus.Point, SynapsePolygonStatus.Point) => minimizer.MinimizePointPoint(firstEdge, secondEdge, firstCache, secondCache),
			(SynapsePolygonStatus.Point, SynapsePolygonStatus.Edge) => minimizer.MinimizePointEdge(firstEdge, secondEdge, firstCache, secondCache),
			(SynapsePolygonStatus.Point, SynapsePolygonStatus.Triangle) => minimizer.MinimizePointFace(firstEdge, secondEdge, firstCache, secondCache),
			(SynapsePolygonStatus.Edge, SynapsePolygonStatus.Edge) => minimizer.MinimizeEdgeEdge(firstEdge, secondEdge, firstCache, secondCache),
			_ => minimizer.MinimizeFaceFace(firstEdge, secondEdge, firstCache, secondCache),
		};

		firstCache.RemoveReference();
		secondCache.RemoveReference();

		return result;
	}

	protected static MinDistanceRecalculationType MinimizeBallPolygon(MinDistanceMinimizer minimizer)
	{
		RealSynapse ballSynapse = minimizer.TargetMinDistance.GetSynapse(0);
		Ball ball = ballSynapse.LinkedObject.ToBall();
		BallCache ballCache = new BallCache { CacheObject = ball.GetCacheObject() };

		RealSynapse polygonSynapse = minimizer.TargetMinDistance.GetSynapse(1);
		Polygon polygon = polygonSynapse.LinkedObject.ToPolygon();
		CompactEdge polygonEdge = polygonSynapse.Edge;

		LedgePointCache polygonCache = new LedgePointCache(polygon, polygonEdge.CompactLedge);
		polygonCache.Synapse = polygonSynapse;

		MinDistanceRecalculationType result = polygonSynapse.Status switch
		{
			SynapsePolygonStatus.Point => minimizer.MinimizeBallPoint(ballCache, polygonEdge, polygonCache),
			SynapsePolygonStatus.Edge => minimizer.MinimizeBallEdge(ballCache, polygonEdge, polygonCache),
			SynapsePolygonStatus.Triangle => minimizer.MinimizeBallFace(ballCache, polygonEdge, polygonCache),
			_ => throw new UnreachableException(),
		};
		polygonCache.RemoveReference();
		ballCache.CacheObject.RemoveReference();

		return result;
	}

	protected static MinDistanceRecalculationType MinimizeSwappedPolygonPolygon(MinDistanceMinimizer minimizer)
	{
		minimizer.SwapSynapses();
		return MinimizePolygonPolygon(minimizer);
	}

	protected static MinDistanceRecalculationType MinimizeBallBall(MinDistanceMinimizer minimizer)
	{
		RealSynapse firstSynapse = minimizer.TargetMinDistance.GetSynapse(0);
		Ball firstBall = firstSynapse.LinkedObject.ToBall();
		ObjectCache firstCache;
		firstCache = firstBall.GetCacheObject();

		RealSynapse secondSynapse = minimizer.TargetMinDistance.GetSynapse(1);
		Ball secondBall = secondSynapse.LinkedObject.ToBall();
		ObjectCache secondCache;
		secondCache = secondBall.GetCacheObject();

		ref readonly FloatPoint firstPosition = ref firstCache.WorldFromObject.Translation;
		ref readonly FloatPoint secondPosition = ref secondCache.WorldFromObject.Translation;

		minimizer.TargetMinDistance.ContactPlane.Subtract(in firstPosition, in secondPosition);
		float squaredLength = minimizer.TargetMinDistance.ContactPlane.SquaredLength();
		float inverseLength;
		if (MathF.Abs(squaredLength) > NumericLimits.DoubleEpsilon)
		{
			inverseLength = FloatMath.InverseSqrt(squaredLength);
		}
		else
		{
			inverseLength = 1.0f;
		}
		minimizer.TargetMinDistance.Length = squaredLength * inverseLength - minimizer.TargetMinDistance.SumExtraRadius;
		minimizer.TargetMinDistance.ContactPlane.Multiply(inverseLength);

		FloatPoint centerDifference = firstCache.CorePosition - secondCache.CorePosition;
		minimizer.TargetMinDistance.ContactDotCenterDifference = centerDifference.DotProduct(in minimizer.TargetMinDistance.ContactPlane);

		firstCache.RemoveReference();
		secondCache.RemoveReference();
		return MinDistanceRecalculationType.Success;
	}

	protected MinDistanceRecalculationType MinimizePointFace(CompactEdge point,
		CompactEdge face,
		LedgePointCache pointLedgeCache,
		LedgePointCache faceLedgeCache)
	{
		FloatPoint pointInFaceSpace = default;
		CompactLedgeSolver.CalculatePositionInOtherSpace(point, pointLedgeCache, faceLedgeCache, ref pointInFaceSpace);

		UnscaledQrResult qrValues = default;
		CompactLedge compactLedge = faceLedgeCache.CompactLedge;
		CompactLedgeSolver.CalculateUnscaledQrValuesInTriangleSpace(compactLedge, face, in pointInFaceSpace, ref qrValues);

		if (!qrValues.IsOutside())
		{
			return MinimizeLeavePointFace(point, in pointInFaceSpace, face, pointLedgeCache, faceLedgeCache);
		}

		CompactEdge edge;
		int edgeIndex;

		float smallestSquaredDistance = NumericLimits.DoubleMax;
		CompactEdge? nearestEdge = null;
		for (edge = face, edgeIndex = 0; edgeIndex < 3; edge = edge.Next, edgeIndex++)
		{
			float squaredDistance = CompactLedgeSolver.CalculatePointEdgeSquaredDistance(in pointInFaceSpace, faceLedgeCache.CompactLedge, edge);
			if (squaredDistance < smallestSquaredDistance)
			{
				smallestSquaredDistance = squaredDistance;
				nearestEdge = edge;
			}
		}
		Debug.Assert(nearestEdge != null);
		return MinimizePointEdge(point, nearestEdge, pointLedgeCache, faceLedgeCache);
	}

	protected MinDistanceRecalculationType MinimizeBallFace(BallCache ballCache, CompactEdge face,
		LedgePointCache faceLedgeCache)
	{
		FloatPoint ballCenterInFaceSpace = default;
		ref readonly FloatPoint ballCenterWorld = ref ballCache.CacheObject.WorldFromObject.Translation;
		faceLedgeCache.CacheObject.TransformPositionToObjectCoords(in ballCenterWorld, ref ballCenterInFaceSpace);

		UnscaledQrResult qrValues = default;
		CompactLedge compactLedge = faceLedgeCache.CompactLedge;
		CompactLedgeSolver.CalculateUnscaledQrValuesInTriangleSpace(compactLedge, face, in ballCenterInFaceSpace, ref qrValues);

		if (!qrValues.IsOutside())
		{
			ref readonly FloatPoint facePointObject = ref CompactLedgeSolver.GetObjectCoordinates(face, faceLedgeCache);

			FloatPoint faceHesseObject = default;
			CompactLedgeSolver.CalculateObjectHesseNotNormalized(face, faceLedgeCache.CompactLedge, ref faceHesseObject);
			faceHesseObject.Normalize();
			FloatPoint contactPlane = default;
			faceLedgeCache.CacheObject.TransformVectorToWorldCoords(in faceHesseObject, ref contactPlane);
			TargetMinDistance.ContactPlane.Set(in contactPlane);

			float distancePlusRadius = ballCenterInFaceSpace.DotProduct(in faceHesseObject) - faceHesseObject.DotProduct(in facePointObject);
			faceLedgeCache.Synapse.UpdateSynapse(face, SynapsePolygonStatus.Triangle);
			if (distancePlusRadius < 0.0f)
			{
				faceLedgeCache.Synapse.UpdateSynapse(face, SynapsePolygonStatus.Backside);
				this.OppositePositionInBacksideSpace.Set(in ballCenterInFaceSpace);
				return MinDistanceRecalculationType.Backside;
			}
			TargetMinDistance.Length = distancePlusRadius - TargetMinDistance.SumExtraRadius;

			FloatPoint centerDifference = ballCache.CacheObject.CorePosition - faceLedgeCache.CacheObject.CorePosition;
			TargetMinDistance.ContactDotCenterDifference = centerDifference.DotProduct(in TargetMinDistance.ContactPlane);
			return MinDistanceRecalculationType.Success;
		}

		CompactEdge edge;
		int edgeIndex;

		float smallestSquaredDistance = NumericLimits.DoubleMax;
		CompactEdge? nearestEdge = null;
		for (edge = face, edgeIndex = 0; edgeIndex < 3; edge = edge.Next, edgeIndex++)
		{
			float squaredDistance = CompactLedgeSolver.CalculatePointEdgeSquaredDistance(in ballCenterInFaceSpace, faceLedgeCache.CompactLedge, edge);
			if (squaredDistance < smallestSquaredDistance)
			{
				smallestSquaredDistance = squaredDistance;
				nearestEdge = edge;
			}
		}
		Debug.Assert(nearestEdge != null);
		return MinimizeBallEdge(ballCache, nearestEdge, faceLedgeCache);
	}

	protected MinDistanceRecalculationType MinimizeLeavePointFace(CompactEdge point, in FloatPoint pointInFaceSpace,
		CompactEdge face,
		LedgePointCache pointLedgeCache,
		LedgePointCache faceLedgeCache)
	{
		if (--StepsBeforeLoopCheck < 0)
		{
			if (CheckForLoop(SynapsePolygonStatus.Point, point, SynapsePolygonStatus.Triangle, face))
			{
				return MinDistanceRecalculationType.EndlessLoop;
			}
		}

		FloatPoint hesseInPointSpace = default;

		float backSideCheckDistance = 0.0f;
		FloatPoint faceHesseInFaceSpace = default;
		CompactLedgeSolver.CalculateObjectHesseNotNormalized(face, faceLedgeCache.CompactLedge, ref faceHesseInFaceSpace);
		faceHesseInFaceSpace.Normalize();
		FloatPoint faceHesseWorld = default;
		faceLedgeCache.CacheObject.TransformVectorToWorldCoords(in faceHesseInFaceSpace, ref faceHesseWorld);
		pointLedgeCache.CacheObject.TransformVectorToObjectCoords(in faceHesseWorld, ref hesseInPointSpace);

		ref readonly FloatPoint facePointInFaceSpace = ref CompactLedgeSolver.GetObjectCoordinates(face, faceLedgeCache);
		TargetMinDistance.Length = faceHesseInFaceSpace.DotProduct(in pointInFaceSpace) - faceHesseInFaceSpace.DotProduct(in facePointInFaceSpace);
		TargetMinDistance.ContactPlane.Set(in faceHesseWorld);

		if (TargetMinDistance.Length < backSideCheckDistance)
		{
			hesseInPointSpace.Multiply(-1.0f);
		}

		TargetMinDistance.Length -= TargetMinDistance.SumExtraRadius;

		FloatPoint centerDifference = pointLedgeCache.CacheObject.CorePosition - faceLedgeCache.CacheObject.CorePosition;
		TargetMinDistance.ContactDotCenterDifference = centerDifference.DotProduct(in TargetMinDistance.ContactPlane);

		float minGradient = 0.0f;
		CompactEdge? nearerNeighborEdge = null;
		ref readonly FloatPoint pointObject = ref CompactLedgeSolver.GetObjectCoordinates(point, pointLedgeCache);

		CompactEdge previousEdge = point.Previous;
		CompactEdge neighborEdge = previousEdge.Opposite.Previous;

		for (; ; neighborEdge = neighborEdge.Opposite.Previous)
		{
			ref readonly FloatPoint neighborPointObject = ref CompactLedgeSolver.GetObjectCoordinates(neighborEdge, pointLedgeCache);
			FloatPoint neighborDirection = default;

			neighborDirection.Subtract(in neighborPointObject, in pointObject);
			float gradient = hesseInPointSpace.DotProduct(in neighborDirection);
			if (gradient < 0)
			{
				float squaredEdgeLength = neighborDirection.SquaredLength();
				gradient *= FloatMath.InverseSqrt(squaredEdgeLength);
				if (gradient < minGradient)
				{
					nearerNeighborEdge = neighborEdge;
					minGradient = gradient;
				}
			}
			if (neighborEdge == previousEdge) break;
		}
		if (nearerNeighborEdge == null)
		{
			pointLedgeCache.Synapse.UpdateSynapse(point, SynapsePolygonStatus.Point);
			faceLedgeCache.Synapse.UpdateSynapse(face, SynapsePolygonStatus.Triangle);

			if (TargetMinDistance.Length + TargetMinDistance.SumExtraRadius < backSideCheckDistance)
			{
				this.OppositePositionInBacksideSpace.Set(in pointInFaceSpace);
				faceLedgeCache.Synapse.UpdateSynapse(face, SynapsePolygonStatus.Backside);
				return MinDistanceRecalculationType.Backside;
			}
			return MinDistanceRecalculationType.Success;
		}

		CompactEdge nearerPoint = nearerNeighborEdge;

		UnscaledQrResult qrValues = default;
		FloatPoint nearerPointInFaceSpace = default;
		CompactLedgeSolver.CalculatePositionInOtherSpace(nearerPoint, pointLedgeCache, faceLedgeCache, ref nearerPointInFaceSpace);
		CompactLedgeSolver.CalculateUnscaledQrValuesInTriangleSpace(face.CompactLedge, face, in nearerPointInFaceSpace, ref qrValues);

		if (!qrValues.IsOutside())
		{
			return MinimizeLeavePointFace(nearerPoint, in nearerPointInFaceSpace, face, pointLedgeCache, faceLedgeCache);
		}

		int violatedQrCount = 0;
		for (int checkIndex = 0; checkIndex < 3; checkIndex++)
		{
			if (qrValues.Checks[checkIndex] >= 0) continue;
			violatedQrCount++;
		}

		int edgeIndex;
		CompactEdge faceEdge;
		if (violatedQrCount == 1)
		{
			for (faceEdge = face, edgeIndex = 0; edgeIndex < 3; faceEdge = faceEdge.Next, edgeIndex++)
			{
				if (qrValues.Checks[edgeIndex] >= 0) continue;

				return MinimizeEdgeEdge(nearerNeighborEdge, faceEdge, pointLedgeCache, faceLedgeCache);
			}
		}

		CompactEdge? bestEdge = null;
		float bestSquaredLength = NumericLimits.DoubleMax;
		for (faceEdge = face, edgeIndex = 0; edgeIndex < 3; faceEdge = faceEdge.Next, edgeIndex++)
		{
			if (qrValues.Checks[edgeIndex] > 0) continue;
			float squaredLength = CompactLedgeSolver.CalculateEdgeEdgeSquaredDistance(nearerNeighborEdge, faceEdge, pointLedgeCache, faceLedgeCache);
			if (squaredLength < bestSquaredLength)
			{
				bestSquaredLength = squaredLength;
				bestEdge = faceEdge;
			}
		}
		Debug.Assert(bestEdge != null);
		return MinimizeEdgeEdge(nearerNeighborEdge, bestEdge, pointLedgeCache, faceLedgeCache);
	}

	protected MinDistanceRecalculationType MinimizeEdgeEdge(CompactEdge firstEdge, CompactEdge secondEdge,
		LedgePointCache firstLedgeCache,
		LedgePointCache secondLedgeCache)
	{
		EdgeEdgeInput edgeEdgeInput = new EdgeEdgeInput(firstEdge, secondEdge, firstLedgeCache, secondLedgeCache);
		UnscaledEdgeEdgeResult edgeEdgeResult = default;
		CompactLedgeSolver.CalculateUnscaledEdgeEdgeValues(edgeEdgeInput, ref edgeEdgeResult);

		if (!edgeEdgeResult.IsOutsideSecondEdge())
		{
			if (edgeEdgeResult.FirstEdgeChecks[0] < 0.0f)
			{
				return MinimizePointEdge(firstEdge, secondEdge, firstLedgeCache, secondLedgeCache);
			}
			if (edgeEdgeResult.FirstEdgeChecks[1] < 0.0f)
			{
				return MinimizePointEdge(firstEdge.Next, secondEdge, firstLedgeCache, secondLedgeCache);
			}
			return MinimizeLeaveEdgeEdge(firstEdge, secondEdge, edgeEdgeInput, in edgeEdgeResult, firstLedgeCache, secondLedgeCache);
		}

		if (!edgeEdgeResult.IsOutsideFirstEdge())
		{
			SortSynapses(secondLedgeCache.Synapse);

			if (edgeEdgeResult.SecondEdgeChecks[0] < 0.0f)
			{
				return MinimizePointEdge(secondEdge, firstEdge, secondLedgeCache, firstLedgeCache);
			}
			else
			{
				return MinimizePointEdge(secondEdge.Next, firstEdge, secondLedgeCache, firstLedgeCache);
			}
		}

		CompactEdge firstNearPoint, secondNearPoint, secondFarPoint, firstFarPoint;

		if (edgeEdgeResult.FirstEdgeChecks[0] < edgeEdgeResult.FirstEdgeChecks[1])
		{
			firstNearPoint = firstEdge;
			firstFarPoint = firstEdge.Next;
		}
		else
		{
			firstNearPoint = firstEdge.Next;
			firstFarPoint = firstEdge;
		}
		if (edgeEdgeResult.SecondEdgeChecks[0] < edgeEdgeResult.SecondEdgeChecks[1])
		{
			secondNearPoint = secondEdge;
			secondFarPoint = secondEdge.Next;
		}
		else
		{
			secondNearPoint = secondEdge.Next;
			secondFarPoint = secondEdge;
		}

		FloatPoint firstNearPointInSecondSpace = default;
		CompactLedgeSolver.CalculatePositionInOtherSpace(firstNearPoint, firstLedgeCache, secondLedgeCache, ref firstNearPointInSecondSpace);
		UnscaledSValueResult firstNearPointSValues = default;
		CompactLedgeSolver.CalculateUnscaledSValuesInEdgeSpace(secondLedgeCache.CompactLedge, secondEdge, in firstNearPointInSecondSpace, ref firstNearPointSValues);

		if (!firstNearPointSValues.IsOutside())
		{
			return MinimizePointEdge(firstNearPoint, secondEdge, firstLedgeCache, secondLedgeCache);
		}

		FloatPoint secondNearPointInFirstSpace = default;
		CompactLedgeSolver.CalculatePositionInOtherSpace(secondNearPoint, secondLedgeCache, firstLedgeCache, ref secondNearPointInFirstSpace);
		UnscaledSValueResult secondNearPointSValues = default;
		CompactLedgeSolver.CalculateUnscaledSValuesInEdgeSpace(firstLedgeCache.CompactLedge, firstEdge, in secondNearPointInFirstSpace, ref secondNearPointSValues);

		if (!secondNearPointSValues.IsOutside())
		{
			SortSynapses(secondLedgeCache.Synapse);
			return MinimizePointEdge(secondNearPoint, firstEdge, secondLedgeCache, firstLedgeCache);
		}

		if (firstNearPointSValues.Checks[0] * edgeEdgeResult.SecondEdgeChecks[0] < 0.0f)
		{
			return MinimizePointPoint(firstNearPoint, secondFarPoint, firstLedgeCache, secondLedgeCache);
		}

		if (secondNearPointSValues.Checks[0] * edgeEdgeResult.FirstEdgeChecks[0] < 0.0f)
		{
			SortSynapses(secondLedgeCache.Synapse);
			return MinimizePointPoint(secondNearPoint, firstFarPoint, secondLedgeCache, firstLedgeCache);
		}

		return MinimizePointPoint(firstNearPoint, secondNearPoint, firstLedgeCache, secondLedgeCache);
	}

	protected MinDistanceRecalculationType MinimizeLeaveEdgeEdge(CompactEdge firstEdge, CompactEdge secondEdge,
		EdgeEdgeInput edgeEdgeInput, in UnscaledEdgeEdgeResult edgeEdgeResult,
		LedgePointCache firstLedgeCache,
		LedgePointCache secondLedgeCache)
	{
		if (--StepsBeforeLoopCheck < 0)
		{
			if (CheckForLoop(SynapsePolygonStatus.Edge, firstEdge, SynapsePolygonStatus.Edge, secondEdge))
			{
				return MinDistanceRecalculationType.EndlessLoop;
			}
		}

		FloatPoint normalInFirstSpace = default;
		FloatPoint normalInSecondSpace = default;
		FloatPoint normalWorld = default;

		int side;
		FloatPoint edgeStartDifference = edgeEdgeInput.SecondEdgePoints[0] - edgeEdgeInput.FirstEdgePointsInSecondSpace[0];

		float unscaledDistance = edgeStartDifference.DotProduct(in edgeEdgeInput.EdgeDirectionsCrossProduct);
		float squaredNormalLength = edgeEdgeInput.EdgeDirectionsCrossProduct.SquaredLength();

		side = (int)(BitConverter.SingleToUInt32Bits(unscaledDistance) >> 31);

		float inverseNormalLength = FloatMath.InverseSqrt(squaredNormalLength);

		normalInSecondSpace.Set(in edgeEdgeInput.EdgeDirectionsCrossProduct);

		secondLedgeCache.CacheObject.TransformVectorToWorldCoords(in normalInSecondSpace, ref normalWorld);
		firstLedgeCache.CacheObject.TransformVectorToObjectCoords(in normalWorld, ref normalInFirstSpace);

		TargetMinDistance.Length = MathF.Abs(unscaledDistance * inverseNormalLength);
		TargetMinDistance.Length -= TargetMinDistance.SumExtraRadius;
		TargetMinDistance.ContactPlane.SetMultiple(in normalWorld, (side - 0.5f) * 2.0f * inverseNormalLength);

		FloatPoint centerDifference = firstLedgeCache.CacheObject.CorePosition - secondLedgeCache.CacheObject.CorePosition;
		TargetMinDistance.ContactDotCenterDifference = centerDifference.DotProduct(in TargetMinDistance.ContactPlane);

		FixedArray4<bool> reverseSideCheck = default;
		FixedArray4<LeaveEdgeEdgeCase> cases = default;
		FixedArray2<FloatPoint> secondPointsInFirstSpace = default;
		CompactLedgeSolver.TransformPositionToOtherSpace(in edgeEdgeInput.SecondEdgePoints[0], secondLedgeCache, firstLedgeCache, ref secondPointsInFirstSpace[0]);
		CompactLedgeSolver.TransformPositionToOtherSpace(in edgeEdgeInput.SecondEdgePoints[1], secondLedgeCache, firstLedgeCache, ref secondPointsInFirstSpace[1]);
		cases[0].Face = firstEdge.Opposite;
		cases[0].Point = edgeEdgeInput.SecondEdge;
		cases[0].PointInFaceSpace = secondPointsInFirstSpace[0];
		cases[0].FaceCache = firstLedgeCache;
		cases[0].PointCache = secondLedgeCache;
		cases[0].NormalInFaceSpace = normalInFirstSpace;

		cases[1].Face = firstEdge;
		cases[1].Point = edgeEdgeInput.SecondEdge.Opposite;
		cases[1].PointInFaceSpace = secondPointsInFirstSpace[1];
		cases[1].FaceCache = firstLedgeCache;
		cases[1].PointCache = secondLedgeCache;
		cases[1].NormalInFaceSpace = normalInFirstSpace;

		cases[2].Face = secondEdge.Opposite;
		cases[2].Point = edgeEdgeInput.FirstEdge;
		cases[2].PointInFaceSpace = edgeEdgeInput.FirstEdgePointsInSecondSpace[0];
		cases[2].FaceCache = secondLedgeCache;
		cases[2].PointCache = firstLedgeCache;
		cases[2].NormalInFaceSpace = normalInSecondSpace;

		cases[3].Face = secondEdge;
		cases[3].Point = edgeEdgeInput.FirstEdge.Opposite;
		cases[3].PointInFaceSpace = edgeEdgeInput.FirstEdgePointsInSecondSpace[1];
		cases[3].FaceCache = secondLedgeCache;
		cases[3].PointCache = firstLedgeCache;
		cases[3].NormalInFaceSpace = normalInSecondSpace;
		for (int caseIndex = 0; caseIndex <= 3; caseIndex++)
		{
			ref LeaveEdgeEdgeCase leaveCase = ref cases[caseIndex];
			CompactLedgeSolver.CalculateObjectHesseNotNormalized(leaveCase.Face, leaveCase.Face.CompactLedge, ref leaveCase.HesseInFaceSpace);
			float sideCheckDistance = leaveCase.NormalInFaceSpace.DotProduct(in leaveCase.HesseInFaceSpace);
			int reverse = (int)(BitConverter.SingleToUInt32Bits(sideCheckDistance) >> 31);
			reverse ^= (caseIndex >> 1) ^ side;
			reverseSideCheck[caseIndex] = reverse != 0;
		}

		float minGradient = -NumericLimits.DoubleResolution * 4;
		CompactEdge? bestEdge = null;
		CompactEdge? bestFace = null;
		LedgePointCache? bestEdgeCache = null;
		LedgePointCache? bestFaceCache = null;
		UnscaledQrResult bestQrValues = default;
		for (int caseIndex = 0; caseIndex <= 3; caseIndex++)
		{
			ref LeaveEdgeEdgeCase faceCase = ref cases[caseIndex];
			ref LeaveEdgeEdgeCase edgeCase = ref cases[(caseIndex ^ side) ^ (reverseSideCheck[caseIndex] ? 1 : 0)];
			float heightDelta;
			FloatPoint edgeDirectionInFaceSpace = default;
			ref LeaveEdgeEdgeCase edgeStartCase = ref cases[caseIndex ^ side];
			ref LeaveEdgeEdgeCase edgeEndCase = ref cases[1 ^ (caseIndex ^ side)];

			edgeDirectionInFaceSpace.Subtract(in edgeStartCase.PointInFaceSpace, in edgeEndCase.PointInFaceSpace);
			heightDelta = edgeDirectionInFaceSpace.DotProduct(in faceCase.HesseInFaceSpace);

			if (heightDelta >= 0.0f) continue;

			float inverseHesseLength = FloatMath.InverseSqrt(faceCase.HesseInFaceSpace.SquaredLength());
			float gradient = heightDelta * FloatMath.InverseSqrt(edgeDirectionInFaceSpace.SquaredLength());
			gradient *= inverseHesseLength;
			if (gradient < minGradient)
			{
				UnscaledQrResult qrValues = default;
				CompactLedgeSolver.CalculateUnscaledQrValuesInTriangleSpace(faceCase.FaceCache.CompactLedge, faceCase.Face, in edgeCase.PointInFaceSpace, ref qrValues);

				if (qrValues.Checks[0] > 0.0f)
				{
					minGradient = gradient;
					bestEdge = edgeCase.Point;
					bestEdgeCache = edgeCase.PointCache;
					bestFace = faceCase.Face;
					bestFaceCache = faceCase.FaceCache;
					bestQrValues = qrValues;
				}
			}
		}
		if (bestEdge == null)
		{
			firstLedgeCache.Synapse.UpdateSynapse(firstEdge, SynapsePolygonStatus.Edge);
			secondLedgeCache.Synapse.UpdateSynapse(secondEdge, SynapsePolygonStatus.Edge);

			if (reverseSideCheck[0] && reverseSideCheck[1])
			{
				firstLedgeCache.Synapse.UpdateSynapse(firstEdge, SynapsePolygonStatus.Backside);
				secondLedgeCache.Synapse.UpdateSynapse(secondEdge, SynapsePolygonStatus.Triangle);
				float secondSValue = edgeEdgeResult.SecondEdgeChecks[0] / (edgeEdgeResult.SecondEdgeChecks[0] + edgeEdgeResult.SecondEdgeChecks[1]);
				this.OppositePositionInBacksideSpace.SetInterpolate(in secondPointsInFirstSpace[0], in secondPointsInFirstSpace[1], secondSValue);
				return MinDistanceRecalculationType.Backside;
			}
			if (reverseSideCheck[2] && reverseSideCheck[3])
			{
				firstLedgeCache.Synapse.UpdateSynapse(firstEdge, SynapsePolygonStatus.Triangle);
				float firstSValue = edgeEdgeResult.FirstEdgeChecks[0] / (edgeEdgeResult.FirstEdgeChecks[0] + edgeEdgeResult.FirstEdgeChecks[1]);
				this.OppositePositionInBacksideSpace.SetInterpolate(in edgeEdgeInput.FirstEdgePointsInSecondSpace[0], in edgeEdgeInput.FirstEdgePointsInSecondSpace[1], firstSValue);
				secondLedgeCache.Synapse.UpdateSynapse(secondEdge, SynapsePolygonStatus.Backside);
				return MinDistanceRecalculationType.Backside;
			}
			return MinDistanceRecalculationType.Success;
		}

		Debug.Assert(bestEdgeCache != null && bestFace != null && bestFaceCache != null);
		SortSynapses(bestEdgeCache.Synapse);

		if (!bestQrValues.IsOutside())
		{
			FloatPoint bestEdgeInFaceSpace = default;
			CompactLedgeSolver.CalculatePositionInOtherSpace(bestEdge, bestEdgeCache, bestFaceCache, ref bestEdgeInFaceSpace);
			return MinimizeLeavePointFace(bestEdge, in bestEdgeInFaceSpace, bestFace, bestEdgeCache, bestFaceCache);
		}

		if (bestQrValues.Checks[2] >= 0.0f)
		{
			return MinimizeEdgeEdge(bestEdge, bestFace.Next, bestEdgeCache, bestFaceCache);
		}

		if (bestQrValues.Checks[1] >= 0.0f)
		{
			return MinimizeEdgeEdge(bestEdge, bestFace.Previous, bestEdgeCache, bestFaceCache);
		}

		float squaredDistanceNext = CompactLedgeSolver.CalculateEdgeEdgeSquaredDistance(bestEdge, bestFace.Next, bestEdgeCache, bestFaceCache);
		float squaredDistancePrevious = CompactLedgeSolver.CalculateEdgeEdgeSquaredDistance(bestEdge, bestFace.Previous.Opposite, bestEdgeCache, bestFaceCache);

		if (squaredDistanceNext > squaredDistancePrevious)
		{
			return MinimizeEdgeEdge(bestEdge, bestFace.Previous, bestEdgeCache, bestFaceCache);
		}
		else
		{
			return MinimizeEdgeEdge(bestEdge, bestFace.Next, bestEdgeCache, bestFaceCache);
		}
	}

	protected MinDistanceRecalculationType MinimizeBallPoint(BallCache ballCache, CompactEdge point, LedgePointCache pointLedgeCache)
	{
		if (--StepsBeforeLoopCheck < 0)
		{
			if (CheckForLoop(SynapsePolygonStatus.Ball, null, SynapsePolygonStatus.Point, point))
			{
				return MinDistanceRecalculationType.EndlessLoop;
			}
		}

		FloatPoint ballCenterInPointSpace = default;

		FloatPoint pointWorld = default; CompactLedgeSolver.GetWorldCoordinates(point, pointLedgeCache, ref pointWorld);
		ref readonly FloatPoint ballCenterWorld = ref ballCache.CacheObject.WorldFromObject.Translation;
		pointLedgeCache.CacheObject.TransformPositionToObjectCoords(in ballCenterWorld, ref ballCenterInPointSpace);

		FloatPoint contactPlane = ballCenterWorld - pointWorld;
		float distancePlusRadius = contactPlane.GetLengthAndNormalize();
		TargetMinDistance.ContactPlane.Set(in contactPlane);

		TargetMinDistance.Length = distancePlusRadius - TargetMinDistance.SumExtraRadius;

		FloatPoint centerDifference = ballCache.CacheObject.CorePosition - pointLedgeCache.CacheObject.CorePosition;
		TargetMinDistance.ContactDotCenterDifference = centerDifference.DotProduct(in TargetMinDistance.ContactPlane);
		float maxGradient = 0;

		CompactEdge? bestEdge = null;

		CompactEdge vertexEdge = point;
		ref readonly FloatPoint pointObject = ref CompactLedgeSolver.GetObjectCoordinates(vertexEdge, pointLedgeCache);

		FloatPoint pointToBallCenter = ballCenterInPointSpace - pointObject;

		float pointProjection = pointToBallCenter.DotProduct(in pointObject);

		vertexEdge = vertexEdge.Previous;
		CompactEdge neighborEdge = vertexEdge.Opposite.Previous;

		for (; ; neighborEdge = neighborEdge.Opposite.Previous)
		{
			ref readonly FloatPoint neighborPointObject = ref CompactLedgeSolver.GetObjectCoordinates(neighborEdge, pointLedgeCache);
			float gradient = pointToBallCenter.DotProduct(in neighborPointObject) - pointProjection;
			if (gradient > 0)
			{
				float inverseLength = FloatMath.InverseSqrt(neighborPointObject.SquaredDistanceTo(in pointObject));
				gradient *= inverseLength;
				if (gradient > maxGradient)
				{
					maxGradient = gradient;
					bestEdge = neighborEdge;
				}
			}
			if (neighborEdge == vertexEdge) break;
		}

		if (bestEdge == null)
		{
			pointLedgeCache.Synapse.UpdateSynapse(point, SynapsePolygonStatus.Point);
			return MinDistanceRecalculationType.Success;
		}
		UnscaledSValueResult sValues = default;
		CompactLedgeSolver.CalculateUnscaledSValuesInEdgeSpace(pointLedgeCache.CompactLedge, bestEdge, in ballCenterInPointSpace, ref sValues);
		if (sValues.Checks[1] <= 0)
		{
			pointLedgeCache.Synapse.UpdateSynapse(point, SynapsePolygonStatus.Point);
			return MinDistanceRecalculationType.Success;
		}

		if (sValues.Checks[0] < 0)
		{
			return MinimizeBallPoint(ballCache, bestEdge, pointLedgeCache);
		}
		return MinimizeBallEdge(ballCache, bestEdge, pointLedgeCache);
	}

	protected MinDistanceRecalculationType MinimizePointPoint(CompactEdge firstPoint, CompactEdge secondPoint,
		LedgePointCache firstLedgeCache,
		LedgePointCache secondLedgeCache)
	{
		if (--StepsBeforeLoopCheck < 0)
		{
			if (CheckForLoop(SynapsePolygonStatus.Point, firstPoint, SynapsePolygonStatus.Point, secondPoint))
			{
				return MinDistanceRecalculationType.EndlessLoop;
			}
		}

		FixedArray2<CompactEdge> points = default;
		points[0] = firstPoint; points[1] = secondPoint;

		FixedArray2<FloatPoint> pointsWorld = default;
		CompactLedgeSolver.GetWorldCoordinates(firstPoint, firstLedgeCache, ref pointsWorld[0]);
		CompactLedgeSolver.GetWorldCoordinates(secondPoint, secondLedgeCache, ref pointsWorld[1]);

		FixedArray2<FloatPoint> pointsInOtherSpace = default;
		secondLedgeCache.CacheObject.TransformPositionToObjectCoords(in pointsWorld[0], ref pointsInOtherSpace[0]);
		firstLedgeCache.CacheObject.TransformPositionToObjectCoords(in pointsWorld[1], ref pointsInOtherSpace[1]);

		float squaredLength = pointsWorld[0].SquaredDistanceTo(in pointsWorld[1]);
		if (squaredLength > NumericLimits.DoubleResolution)
		{
			float inverseLength = FloatMath.InverseSqrt(squaredLength);
			TargetMinDistance.Length = squaredLength * inverseLength - TargetMinDistance.SumExtraRadius;
			TargetMinDistance.ContactPlane.SubtractAndMultiply(in pointsWorld[0], in pointsWorld[1], inverseLength);
		}
		else
		{
			return MinDistanceRecalculationType.EndlessLoop;
		}

		FloatPoint centerDifference = firstLedgeCache.CacheObject.CorePosition - secondLedgeCache.CacheObject.CorePosition;
		TargetMinDistance.ContactDotCenterDifference = centerDifference.DotProduct(in TargetMinDistance.ContactPlane);

		FixedArray2<LedgePointCache> ledgeCaches = default;
		ledgeCaches[0] = firstLedgeCache; ledgeCaches[1] = secondLedgeCache;
		float maxGradient = 0.0f;

		int bestPointIndex = -1;
		CompactEdge? bestEdge = null;
		CompactEdge? bestPoint = null;
		LedgePointCache? bestEdgeCache = null;
		LedgePointCache? bestPointCache = null;

		for (int pointIndex = 1; pointIndex >= 0; pointIndex--)
		{
			LedgePointCache otherCache = ledgeCaches[1 - pointIndex];

			ref FloatPoint pointInOtherSpace = ref pointsInOtherSpace[pointIndex];
			CompactEdge otherEdge = points[1 - pointIndex];
			ref readonly FloatPoint otherPointObject = ref CompactLedgeSolver.GetObjectCoordinates(otherEdge, otherCache);
			FloatPoint otherToPoint = pointInOtherSpace - otherPointObject;

			float otherPointProjection = otherToPoint.DotProduct(in otherPointObject);

			otherEdge = otherEdge.Previous;

			CompactEdge neighborEdge = otherEdge.Opposite.Previous;

			for (; ; neighborEdge = neighborEdge.Opposite.Previous)
			{
				ref readonly FloatPoint neighborPointObject = ref CompactLedgeSolver.GetObjectCoordinates(neighborEdge, otherCache);
				float gradient = otherToPoint.DotProduct(in neighborPointObject) - otherPointProjection;
				if (gradient > 0)
				{
					float inverseLength = FloatMath.InverseSqrt(neighborPointObject.SquaredDistanceTo(in otherPointObject));
					gradient *= inverseLength;
					if (gradient > maxGradient)
					{
						bestPointIndex = pointIndex;
						maxGradient = gradient;
						bestEdge = neighborEdge;
						bestPoint = points[pointIndex];
						bestEdgeCache = otherCache;
						bestPointCache = ledgeCaches[pointIndex];
					}
				}
				if (neighborEdge == otherEdge) break;
			}
		}

		if (bestEdge == null)
		{
			firstLedgeCache.Synapse.UpdateSynapse(firstPoint, SynapsePolygonStatus.Point);
			secondLedgeCache.Synapse.UpdateSynapse(secondPoint, SynapsePolygonStatus.Point);

			return MinDistanceRecalculationType.Success;
		}

		Debug.Assert(bestEdgeCache != null && bestPoint != null && bestPointCache != null);
		UnscaledSValueResult sValues = default;
		CompactLedgeSolver.CalculateUnscaledSValuesInEdgeSpace(bestEdgeCache.CompactLedge, bestEdge, in pointsInOtherSpace[bestPointIndex], ref sValues);
		if (sValues.Checks[1] <= 0)
		{
			firstLedgeCache.Synapse.UpdateSynapse(firstPoint, SynapsePolygonStatus.Point);
			secondLedgeCache.Synapse.UpdateSynapse(secondPoint, SynapsePolygonStatus.Point);

			return MinDistanceRecalculationType.Success;
		}

		if (sValues.Checks[0] < 0.0f)
		{
			SortSynapses(bestEdgeCache.Synapse);
			return MinimizePointPoint(bestEdge, bestPoint, bestEdgeCache, bestPointCache);
		}

		SortSynapses(bestPointCache.Synapse);
		return MinimizeLeavePointEdge(bestPoint, bestEdge, bestPointCache, bestEdgeCache);
	}

	protected MinDistanceRecalculationType MinimizeBallEdge(BallCache ballCache, CompactEdge edge,
		LedgePointCache edgeLedgeCache)
	{
		FloatPoint ballCenterInEdgeSpace = default;
		ref readonly FloatPoint ballCenterWorld = ref ballCache.CacheObject.WorldFromObject.Translation;
		edgeLedgeCache.CacheObject.TransformPositionToObjectCoords(in ballCenterWorld, ref ballCenterInEdgeSpace);

		UnscaledSValueResult sValues = default;
		CompactLedgeSolver.CalculateUnscaledSValuesInEdgeSpace(edgeLedgeCache.CompactLedge, edge, in ballCenterInEdgeSpace, ref sValues);

		if (sValues.Checks[0] < 0.0f)
		{
			return MinimizeBallPoint(ballCache, edge, edgeLedgeCache);
		}

		if (sValues.Checks[1] < 0.0f)
		{
			return MinimizeBallPoint(ballCache, edge.Next, edgeLedgeCache);
		}
		return MinimizeLeaveBallEdge(ballCache, edge, edgeLedgeCache);
	}

	protected MinDistanceRecalculationType MinimizeLeaveBallEdge(BallCache ballCache, CompactEdge edge,
		LedgePointCache edgeLedgeCache)
	{
		if (--StepsBeforeLoopCheck < 0)
		{
			if (CheckForLoop(SynapsePolygonStatus.Ball, null, SynapsePolygonStatus.Edge, edge))
			{
				return MinDistanceRecalculationType.EndlessLoop;
			}
		}

		FloatPoint ballCenterInEdgeSpace = default;
		ref readonly FloatPoint ballCenterWorld = ref ballCache.CacheObject.WorldFromObject.Translation;
		edgeLedgeCache.CacheObject.TransformPositionToObjectCoords(in ballCenterWorld, ref ballCenterInEdgeSpace);

		ref readonly FloatPoint edgeStart = ref CompactLedgeSolver.GetObjectCoordinates(edge, edgeLedgeCache);
		ref readonly FloatPoint edgeEnd = ref CompactLedgeSolver.GetObjectCoordinates(edge.Next, edgeLedgeCache);
		ref readonly FloatPoint triangleOtherPoint = ref CompactLedgeSolver.GetObjectCoordinates(edge.Previous, edgeLedgeCache);
		ref readonly FloatPoint oppositeTriangleOtherPoint = ref CompactLedgeSolver.GetObjectCoordinates(edge.Opposite.Previous, edgeLedgeCache);

		FloatPoint edgeDirection = edgeEnd - edgeStart;

		FloatPoint edgeStartToPoint = ballCenterInEdgeSpace - edgeStart;

		FloatPoint edgeStartToTriangle = triangleOtherPoint - edgeStart;
		FloatPoint edgeStartToOppositeTriangle = oppositeTriangleOtherPoint - edgeStart;

		FloatPoint triangleHesse = default; triangleHesse.CalculateCrossProduct(in edgeDirection, in edgeStartToTriangle);
		FloatPoint oppositeTriangleHesse = default; oppositeTriangleHesse.CalculateCrossProduct(in edgeStartToOppositeTriangle, in edgeDirection);

		FixedArray2<float> heightAboveTriangles = default;
		heightAboveTriangles[0] = edgeStartToPoint.DotProduct(in triangleHesse);
		heightAboveTriangles[1] = edgeStartToPoint.DotProduct(in oppositeTriangleHesse);

		UnscaledQrResult triangleQrValues = default, oppositeTriangleQrValues = default;
		CompactLedgeSolver.CalculateUnscaledQrValuesInTriangleSpace(edgeLedgeCache.CompactLedge, edge, in ballCenterInEdgeSpace, ref triangleQrValues);
		CompactLedgeSolver.CalculateUnscaledQrValuesInTriangleSpace(edgeLedgeCache.CompactLedge, edge.Opposite, in ballCenterInEdgeSpace, ref oppositeTriangleQrValues);

		if (triangleQrValues.Checks[0] > 0.0f)
		{
			if (oppositeTriangleQrValues.Checks[0] > 0.0f)
			{
				if (heightAboveTriangles[1] > 0)
				{
					return MinimizeBallFace(ballCache, edge.Opposite, edgeLedgeCache);
				}
			}
			return MinimizeBallFace(ballCache, edge, edgeLedgeCache);
		}

		if (oppositeTriangleQrValues.Checks[0] > 0.0f)
		{
			return MinimizeBallFace(ballCache, edge.Opposite, edgeLedgeCache);
		}

		if (heightAboveTriangles[0] < -NumericLimits.DoubleEpsilon && heightAboveTriangles[1] < -NumericLimits.DoubleEpsilon)
		{
			this.OppositePositionInBacksideSpace.Set(in ballCenterInEdgeSpace);
			edgeLedgeCache.Synapse.UpdateSynapse(edge, SynapsePolygonStatus.Backside);
			return MinDistanceRecalculationType.Backside;
		}

		FloatPoint perpendicular = default;
		perpendicular.CalculateCrossProduct(in edgeDirection, in edgeStartToPoint);

		float inverseSquaredEdgeLength = 1.0f / edgeDirection.SquaredLength();
		float squaredDistance = perpendicular.SquaredLength() * inverseSquaredEdgeLength;
		float inverseDistance = FloatMath.InverseSqrt(squaredDistance);
		TargetMinDistance.Length = squaredDistance * inverseDistance - TargetMinDistance.SumExtraRadius;

		perpendicular.CalculateCrossProduct(in edgeDirection, in perpendicular);

		edgeLedgeCache.CacheObject.TransformVectorToWorldCoords(in perpendicular, ref perpendicular);

		TargetMinDistance.ContactPlane.SetMultiple(in perpendicular, -inverseDistance * inverseSquaredEdgeLength);

		FloatPoint centerDifference = ballCache.CacheObject.CorePosition - edgeLedgeCache.CacheObject.CorePosition;
		TargetMinDistance.ContactDotCenterDifference = centerDifference.DotProduct(in TargetMinDistance.ContactPlane);

		edgeLedgeCache.Synapse.UpdateSynapse(edge, SynapsePolygonStatus.Edge);

		return MinDistanceRecalculationType.Success;
	}

	protected MinDistanceRecalculationType MinimizePointEdge(CompactEdge point, CompactEdge edge,
		LedgePointCache pointLedgeCache,
		LedgePointCache edgeLedgeCache)
	{
		FloatPoint pointInEdgeSpace = default;
		CompactLedgeSolver.CalculatePositionInOtherSpace(point, pointLedgeCache, edgeLedgeCache, ref pointInEdgeSpace);

		UnscaledSValueResult sValues = default;
		CompactLedgeSolver.CalculateUnscaledSValuesInEdgeSpace(edgeLedgeCache.CompactLedge, edge, in pointInEdgeSpace, ref sValues);

		if (sValues.Checks[0] < 0.0f)
		{
			return MinimizePointPoint(point, edge, pointLedgeCache, edgeLedgeCache);
		}
		if (sValues.Checks[1] < 0.0f)
		{
			return MinimizePointPoint(point, edge.Next, pointLedgeCache, edgeLedgeCache);
		}
		return MinimizeLeavePointEdge(point, edge, pointLedgeCache, edgeLedgeCache);
	}

	protected MinDistanceRecalculationType MinimizeLeavePointEdge(CompactEdge point, CompactEdge edge,
		LedgePointCache pointLedgeCache,
		LedgePointCache edgeLedgeCache)
	{
		if (--StepsBeforeLoopCheck < 0)
		{
			if (CheckForLoop(SynapsePolygonStatus.Point, point, SynapsePolygonStatus.Edge, edge))
			{
				return MinDistanceRecalculationType.EndlessLoop;
			}
		}

		FloatPoint pointInEdgeSpace = default;
		CompactLedgeSolver.CalculatePositionInOtherSpace(point, pointLedgeCache, edgeLedgeCache, ref pointInEdgeSpace);

		ref readonly FloatPoint edgeStart = ref CompactLedgeSolver.GetObjectCoordinates(edge, edgeLedgeCache);
		ref readonly FloatPoint edgeEnd = ref CompactLedgeSolver.GetObjectCoordinates(edge.Next, edgeLedgeCache);
		ref readonly FloatPoint triangleOtherPoint = ref CompactLedgeSolver.GetObjectCoordinates(edge.Previous, edgeLedgeCache);
		ref readonly FloatPoint oppositeTriangleOtherPoint = ref CompactLedgeSolver.GetObjectCoordinates(edge.Opposite.Previous, edgeLedgeCache);

		FloatPoint edgeDirection = edgeEnd - edgeStart;

		FloatPoint edgeStartToPoint = pointInEdgeSpace - edgeStart;

		FloatPoint edgeStartToTriangle = triangleOtherPoint - edgeStart;
		FloatPoint edgeStartToOppositeTriangle = oppositeTriangleOtherPoint - edgeStart;

		FloatPoint triangleHesse = default; triangleHesse.CalculateCrossProduct(in edgeDirection, in edgeStartToTriangle);
		FloatPoint oppositeTriangleHesse = default; oppositeTriangleHesse.CalculateCrossProduct(in edgeStartToOppositeTriangle, in edgeDirection);

		FixedArray2<float> heightAboveTriangles = default;
		heightAboveTriangles[0] = edgeStartToPoint.DotProduct(in triangleHesse);
		heightAboveTriangles[1] = edgeStartToPoint.DotProduct(in oppositeTriangleHesse);

		UnscaledQrResult triangleQrValues = default, oppositeTriangleQrValues = default;
		CompactLedgeSolver.CalculateUnscaledQrValuesInTriangleSpace(edgeLedgeCache.CompactLedge, edge, in pointInEdgeSpace, ref triangleQrValues);
		CompactLedgeSolver.CalculateUnscaledQrValuesInTriangleSpace(edgeLedgeCache.CompactLedge, edge.Opposite, in pointInEdgeSpace, ref oppositeTriangleQrValues);

		if (triangleQrValues.Checks[0] > 0.0f)
		{
			if (oppositeTriangleQrValues.Checks[0] > 0.0f)
			{
				if (heightAboveTriangles[1] > 0)
				{
					return MinimizePointFace(point, edge.Opposite, pointLedgeCache, edgeLedgeCache);
				}
			}
			return MinimizePointFace(point, edge, pointLedgeCache, edgeLedgeCache);
		}

		if (oppositeTriangleQrValues.Checks[0] > 0.0f)
		{
			return MinimizePointFace(point, edge.Opposite, pointLedgeCache, edgeLedgeCache);
		}

		if (heightAboveTriangles[0] < 0 && heightAboveTriangles[1] < 0)
		{
			pointLedgeCache.Synapse.UpdateSynapse(point, SynapsePolygonStatus.Point);
			edgeLedgeCache.Synapse.UpdateSynapse(edge, SynapsePolygonStatus.Backside);
			this.OppositePositionInBacksideSpace.Set(in pointInEdgeSpace);
			return MinDistanceRecalculationType.Backside;
		}

		FloatPoint perpendicular = default;
		float squaredDistance;
		perpendicular.CalculateCrossProduct(in edgeDirection, in edgeStartToPoint);

		float inverseSquaredEdgeLength = 1.0f / edgeDirection.SquaredLength();
		squaredDistance = perpendicular.SquaredLength() * inverseSquaredEdgeLength;
		if (squaredDistance > NumericLimits.DoubleEpsilon)
		{
			float inverseDistance = FloatMath.InverseSqrt(squaredDistance);
			TargetMinDistance.Length = squaredDistance * inverseDistance - TargetMinDistance.SumExtraRadius;
			perpendicular.CalculateCrossProduct(in edgeDirection, in perpendicular);
			edgeLedgeCache.CacheObject.TransformVectorToWorldCoords(in perpendicular, ref perpendicular);
			TargetMinDistance.ContactPlane.SetMultiple(in perpendicular, -inverseDistance * inverseSquaredEdgeLength);
		}
		else
		{
			TargetMinDistance.Length = -TargetMinDistance.SumExtraRadius;
			FloatPoint orthogonal = default; orthogonal.CalculateOrthogonal(in edgeDirection);
			orthogonal.Normalize();
			TargetMinDistance.ContactPlane.Set(in orthogonal);
		}

		FloatPoint centerDifference = pointLedgeCache.CacheObject.CorePosition - edgeLedgeCache.CacheObject.CorePosition;
		TargetMinDistance.ContactDotCenterDifference = centerDifference.DotProduct(in TargetMinDistance.ContactPlane);

		pointLedgeCache.CacheObject.TransformVectorToObjectCoords(in perpendicular, ref perpendicular);

		CompactEdge? bestNeighborEdge = null;
		float maxSValue = NumericLimits.DoubleResolution * squaredDistance;

		ref readonly FloatPoint pointObject = ref CompactLedgeSolver.GetObjectCoordinates(point, pointLedgeCache);

		CompactEdge previousEdge = point.Previous;
		CompactEdge neighborEdge = previousEdge.Opposite.Previous;

		for (; ; neighborEdge = neighborEdge.Opposite.Previous)
		{
			FloatPoint neighborDirection = CompactLedgeSolver.GetObjectCoordinates(neighborEdge, pointLedgeCache) - pointObject;
			float angle = neighborDirection.DotProduct(in perpendicular);
			if (angle > 0)
			{
				angle *= FloatMath.InverseSqrt(neighborDirection.SquaredLength());
				if (angle > maxSValue)
				{
					maxSValue = angle;
					bestNeighborEdge = neighborEdge;
				}
			}
			if (neighborEdge == previousEdge) break;
		}

		while (bestNeighborEdge != null)
		{
			if (maxSValue < NumericLimits.WorldResolution)
			{
				EdgeEdgeInput edgeEdgeInput = new EdgeEdgeInput(edge, bestNeighborEdge, edgeLedgeCache, pointLedgeCache);
				UnscaledEdgeEdgeResult edgeEdgeResult = default;
				ResultCode result = CompactLedgeSolver.CalculateUnscaledEdgeEdgeValues(edgeEdgeInput, ref edgeEdgeResult);
				if (result == ResultCode.Fault || edgeEdgeResult.SecondEdgeChecks[0] < 0.0f)
				{
					break;
				}
			}
			return MinimizeEdgeEdge(bestNeighborEdge, edge, pointLedgeCache, edgeLedgeCache);
		}

		pointLedgeCache.Synapse.UpdateSynapse(point, SynapsePolygonStatus.Point);
		edgeLedgeCache.Synapse.UpdateSynapse(edge, SynapsePolygonStatus.Edge);

		return MinDistanceRecalculationType.Success;
	}
}
