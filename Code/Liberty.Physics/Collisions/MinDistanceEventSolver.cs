using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class MinDistanceEventSolver
{
	public float SumMaxSurfaceRotationSpeed;
	public float ProjectedCenterSpeed;
	public float MaxCollisionSpeed;
	public float WorstCaseSpeed;
	public required MinDistance TargetMinDistance;
	public PhysicsTime CurrentTime;
	public PhysicsTime MaxTime;

	public CollisionType EventTypeOut;
	public PhysicsTime EventTimeOut;

	protected static Action<MinDistanceEventSolver>[,] EventFunctionTable = new Action<MinDistanceEventSolver>[(int)SynapsePolygonStatus.MaxLegal, (int)SynapsePolygonStatus.MaxLegal];

	public void CalculateTimeOfNextEvent()
	{
		SynapsePolygonStatus firstStatus = TargetMinDistance.GetSortedSynapse(0).GetStatus();
		SynapsePolygonStatus secondStatus = TargetMinDistance.GetSortedSynapse(1).GetStatus();
		EventFunctionTable[(int)firstStatus, (int)secondStatus](this);
	}

	static MinDistanceEventSolver()
	{
		InitializeEventFunctionTable();
	}

	protected void CalculateNextEventPointFace(CompactEdge point, CompactEdge face,
		LedgePointCache pointLedgeCache,
		LedgePointCache faceLedgeCache)
	{
		MatrixCache pointMatrixCache = new MatrixCache(pointLedgeCache.CacheObject);
		MatrixCache faceMatrixCache = new MatrixCache(faceLedgeCache.CacheObject);

		float maxRotationSpeed = pointMatrixCache.Core.AbsoluteOmega + faceMatrixCache.Core.AbsoluteOmega;
		EventTimeOut = MaxTime;

		PointFaceCollisionSolver collisionSolver = new PointFaceCollisionSolver();

		{
			collisionSolver.PointObject.Set(in CompactLedgeSolver.GetObjectCoordinates(point, pointLedgeCache));
			collisionSolver.PointOfAreaObject.Set(in CompactLedgeSolver.GetObjectCoordinates(face, faceLedgeCache));

			CompactLedgeSolver.CalculateObjectHesseNotNormalized(face, faceLedgeCache.GetCompactLedge(), ref collisionSolver.HesseOfAreaObject);
			collisionSolver.HesseOfAreaObject.Normalize();

			collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);

			float radius = TargetMinDistance.SumExtraRadius;
			float securityDistance = TargetMinDistance.GetCollisionDistance() + radius;
			float realCollisionDistance = MinDistanceSettings.Instance.RealCollisionDistance + 0.5f * radius;
			float currentLength = TargetMinDistance.Length + radius;
			bool result = collisionSolver.FindFirstTimeForCollisionValue(securityDistance, realCollisionDistance, CurrentTime, EventTimeOut,
				pointMatrixCache, faceMatrixCache, currentLength, ref EventTimeOut);
			if (result)
			{
				EventTypeOut = CollisionType.PointFaceCollision;
			}
		}

		PointFaceToNeighborSolver neighborSolver = new PointFaceToNeighborSolver();

		neighborSolver.HesseOfAreaObject = collisionSolver.HesseOfAreaObject;
		float sectorChangeThreshold;
		{
			float realDistance = (TargetMinDistance.GetCollisionDistance() < TargetMinDistance.Length) ? TargetMinDistance.GetCollisionDistance() : TargetMinDistance.Length;
			realDistance += TargetMinDistance.SumExtraRadius * 0.1f;
			sectorChangeThreshold = -MinDistanceSettings.Instance.MinDistanceChangeForceDistance * faceLedgeCache.GetCore().InverseObjectDiameter;
			sectorChangeThreshold *= realDistance;
			sectorChangeThreshold /= TargetMinDistance.GetCollisionDistance();
		}
		FloatPoint faceHesseWorld = default;
		FloatPoint faceHesseInPointObject = default;
		{
			faceLedgeCache.GetObjectCache().WorldFromObject.TransformVector(in neighborSolver.HesseOfAreaObject, ref faceHesseWorld);
			pointLedgeCache.GetObjectCache().WorldFromObject.InverseTransformVector(in faceHesseWorld, ref faceHesseInPointObject);
		}

		neighborSolver.SetMaxDeviation(maxRotationSpeed + NumericLimits.DoubleEpsilon);
		float maxGradientChange = neighborSolver.MaxDeviation * (EventTimeOut - CurrentTime);

		ref readonly FloatPoint pointObject = ref CompactLedgeSolver.GetObjectCoordinates(point, pointLedgeCache);
		for (CompactEdge neighborEdge = point.GetPrevious().GetOpposite(); ; neighborEdge = neighborEdge.GetPrevious().GetOpposite())
		{
			ref readonly FloatPoint neighborPointObject = ref CompactLedgeSolver.GetObjectCoordinates(neighborEdge.GetNext(), pointLedgeCache);
			FloatPoint neighborDirectionObject = default;
			neighborDirectionObject.Subtract(in neighborPointObject, in pointObject);
			float gradient = faceHesseInPointObject.DotProduct(in neighborDirectionObject);
			float squaredLength = neighborDirectionObject.SquaredLength();
			float inverseLength = FloatMath.InverseSqrt(squaredLength);
			gradient *= inverseLength;
			if (gradient < maxGradientChange)
			{
				neighborSolver.NeighborDirectionObject.SetMultiple(in neighborDirectionObject, inverseLength);
				bool foundFlag;
				foundFlag = neighborSolver.FindFirstTimeForValue(sectorChangeThreshold, CurrentTime, EventTimeOut, 0,
					pointMatrixCache, faceMatrixCache, gradient, ref EventTimeOut);
				if (foundFlag)
				{
					EventTypeOut = CollisionType.PointFaceToNeighbor;
				}
			}
			if (neighborEdge == point) break;
		}
	}

	protected void CalculateNextEventBallFace(CompactEdge face,
		ObjectCache ballObjectCache,
		LedgePointCache faceLedgeCache)
	{
		MatrixCache ballMatrixCache = new MatrixCache(ballObjectCache);
		MatrixCache faceMatrixCache = new MatrixCache(faceLedgeCache.CacheObject);

		PointFaceCollisionSolver collisionSolver = new PointFaceCollisionSolver();
		{
			collisionSolver.PointObject.SetToZero();
			collisionSolver.PointOfAreaObject.Set(in CompactLedgeSolver.GetObjectCoordinates(face, faceLedgeCache));

			CompactLedgeSolver.CalculateObjectHesseNotNormalized(face, faceLedgeCache.GetCompactLedge(), ref collisionSolver.HesseOfAreaObject);
			collisionSolver.HesseOfAreaObject.Normalize();
			collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);

			float radius = TargetMinDistance.SumExtraRadius;
			float securityDistance = TargetMinDistance.GetCollisionDistance() + radius;
			float realCollisionDistance = MinDistanceSettings.Instance.RealCollisionDistance + 0.5f * radius;
			float currentLength = TargetMinDistance.Length + radius;

			bool result = collisionSolver.FindFirstTimeForCollisionValue(securityDistance, realCollisionDistance, CurrentTime, MaxTime,
				ballMatrixCache, faceMatrixCache, currentLength, ref EventTimeOut);
			if (result)
			{
				EventTypeOut = CollisionType.PointFaceCollision;
			}
		}
	}

	protected void CalculateNextEventEdgeEdge(CompactEdge firstEdge,
		CompactEdge secondEdge,
		LedgePointCache firstLedgeCache,
		LedgePointCache secondLedgeCache)
	{
		MatrixCache firstMatrixCache = new MatrixCache(firstLedgeCache.CacheObject);
		MatrixCache secondMatrixCache = new MatrixCache(secondLedgeCache.CacheObject);

		EdgeEdgeCollisionSolver collisionSolver = new EdgeEdgeCollisionSolver();
		float sumAbsoluteOmega;
		{
			Core firstCore = firstLedgeCache.GetCore();
			Core secondCore = secondLedgeCache.GetCore();
			sumAbsoluteOmega = firstCore.AbsoluteOmega + secondCore.AbsoluteOmega;
		}

		EventTimeOut = MaxTime;
		int side;

		{
			ref readonly FloatPoint firstEdgeStart = ref CompactLedgeSolver.GetObjectCoordinates(firstEdge, firstLedgeCache);
			ref readonly FloatPoint firstEdgeEnd = ref CompactLedgeSolver.GetObjectCoordinates(firstEdge.GetNext(), firstLedgeCache);
			ref readonly FloatPoint secondEdgeStart = ref CompactLedgeSolver.GetObjectCoordinates(secondEdge, secondLedgeCache);
			ref readonly FloatPoint secondEdgeEnd = ref CompactLedgeSolver.GetObjectCoordinates(secondEdge.GetNext(), secondLedgeCache);

			collisionSolver.FirstEdgeDirectionObject.Subtract(in firstEdgeEnd, in firstEdgeStart);
			collisionSolver.FirstEdgeDirectionObject.Normalize();
			collisionSolver.SecondEdgeDirectionObject.Subtract(in secondEdgeEnd, in secondEdgeStart);
			collisionSolver.SecondEdgeDirectionObject.Normalize();

			collisionSolver.FirstEdgePointObject.Set(in firstEdgeStart);
			collisionSolver.SecondEdgePointObject.Set(in secondEdgeStart);
			collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);

			{
				FloatPoint firstDirectionWorldNow = default, secondDirectionWorldNow = default;
				secondLedgeCache.CacheObject.WorldFromObject.TransformVector(in collisionSolver.SecondEdgeDirectionObject, ref secondDirectionWorldNow);
				firstLedgeCache.CacheObject.WorldFromObject.TransformVector(in collisionSolver.FirstEdgeDirectionObject, ref firstDirectionWorldNow);

				FloatPoint crossProduct = default;
				crossProduct.CalculateCrossProduct(in firstDirectionWorldNow, in secondDirectionWorldNow);
				float sideValue = -crossProduct.DotProduct(in TargetMinDistance.ContactPlane);

				if (sideValue > 0.0f)
				{
					side = 0;
					collisionSolver.DistanceSign = -1.0f;
				}
				else
				{
					side = 1;
					collisionSolver.DistanceSign = 1.0f;
				}
			}

			bool found =
				collisionSolver.FindFirstTimeForCollisionValue(TargetMinDistance.GetCollisionDistance(), MinDistanceSettings.Instance.RealCollisionDistance,
					CurrentTime, EventTimeOut,
					firstMatrixCache, secondMatrixCache, null, ref EventTimeOut);
			if (found)
			{
				EventTypeOut = CollisionType.EdgeEdgeCollision;
			}
		}

		EdgeEdgeParallelSolver parallelSolver = new EdgeEdgeParallelSolver();
		{
			parallelSolver.FirstEdgeDirectionObject.Set(in collisionSolver.FirstEdgeDirectionObject);
			parallelSolver.SecondEdgeDirectionObject.Set(in collisionSolver.SecondEdgeDirectionObject);
			float deviation = sumAbsoluteOmega + sumAbsoluteOmega;
			parallelSolver.SetMaxDeviation(deviation + NumericLimits.DoubleEpsilon);
			bool found =
				parallelSolver.FindFirstTimeForValue(NumericLimits.DoubleEpsilon,
					CurrentTime, EventTimeOut, 0,
					firstMatrixCache, secondMatrixCache, null, ref EventTimeOut);
			if (found)
			{
				EventTypeOut = CollisionType.EdgeEdgeParallel;
			}
		}

		FixedArray4<CompactEdge> faces = default;
		faces[0] = firstEdge.GetOpposite();
		faces[1] = firstEdge;
		faces[2] = secondEdge.GetOpposite();
		faces[3] = secondEdge;

		ref FloatPoint EdgeDirectionObject(int edgeIndex)
		{
			if (edgeIndex < 2) return ref collisionSolver.SecondEdgeDirectionObject;
			return ref collisionSolver.FirstEdgeDirectionObject;
		}

		FixedArray4<int> reversed = default;
		reversed[0] = side;
		reversed[1] = 1 - side;
		reversed[2] = side;
		reversed[3] = 1 - side;

		FixedArray4<MatrixCache> matrixCaches = default;
		matrixCaches[0] = secondMatrixCache;
		matrixCaches[1] = secondMatrixCache;
		matrixCaches[2] = firstMatrixCache;
		matrixCaches[3] = firstMatrixCache;

		FixedArray4<LedgePointCache> ledgeCaches = default;
		ledgeCaches[0] = secondLedgeCache;
		ledgeCaches[1] = secondLedgeCache;
		ledgeCaches[2] = firstLedgeCache;
		ledgeCaches[3] = firstLedgeCache;

		VectorParallelAreaSolver edgeFaceSolver = new VectorParallelAreaSolver();
		edgeFaceSolver.SetMaxDeviation(sumAbsoluteOmega + NumericLimits.DoubleEpsilon);

		for (int caseIndex = 0; caseIndex <= 3; caseIndex++)
		{
			if (reversed[caseIndex] == 0)
			{
				edgeFaceSolver.EdgeDirectionObject.SetMultiple(in EdgeDirectionObject(caseIndex), -1.0f);
			}
			else
			{
				edgeFaceSolver.EdgeDirectionObject.Set(in EdgeDirectionObject(caseIndex));
			}
			CompactEdge face = faces[caseIndex];
			CompactLedgeSolver.CalculateObjectHesseNotNormalized(face, ledgeCaches[3 - caseIndex].GetCompactLedge(), ref edgeFaceSolver.HesseOfAreaObject);
			edgeFaceSolver.HesseOfAreaObject.Normalize();

			MatrixCache edgeMatrixCache = matrixCaches[caseIndex];
			MatrixCache faceMatrixCache = matrixCaches[3 - caseIndex];

			float sectorChangeThreshold = -MinDistanceSettings.Instance.MinDistanceChangeForceDistance * edgeMatrixCache.Core.InverseObjectDiameter;
			bool found = edgeFaceSolver.FindFirstTimeForValue(sectorChangeThreshold,
				CurrentTime, EventTimeOut, 0,
				edgeMatrixCache, faceMatrixCache, null, ref EventTimeOut);
			if (found)
			{
				EventTypeOut = CollisionType.EdgeEdgeToPointFace;
			}
		}
	}

	protected void CalculateNextEventPointPoint(CompactEdge firstPoint,
		CompactEdge secondPoint,
		LedgePointCache firstLedgeCache,
		LedgePointCache secondLedgeCache)
	{
		MatrixCache firstMatrixCache = new MatrixCache(firstLedgeCache.CacheObject);
		MatrixCache secondMatrixCache = new MatrixCache(secondLedgeCache.CacheObject);

		Core firstCore = firstLedgeCache.GetCore();
		Core secondCore = secondLedgeCache.GetCore();

		EventTimeOut = MaxTime;
		FixedArray2<FloatPoint> pointsObject = default;
		ref readonly FloatPoint firstPointObject = ref CompactLedgeSolver.GetObjectCoordinates(firstPoint, firstLedgeCache);
		ref readonly FloatPoint secondPointObject = ref CompactLedgeSolver.GetObjectCoordinates(secondPoint, secondLedgeCache);
		pointsObject[0] = firstPointObject;
		pointsObject[1] = secondPointObject;
		{
			TwoPointDistanceSolver collisionSolver = new TwoPointDistanceSolver();
			collisionSolver.FirstPointObject.Set(in firstPointObject);
			collisionSolver.SecondPointObject.Set(in secondPointObject);

			collisionSolver.NormalizedDirectionWorldAtStart.SetMultiple(in TargetMinDistance.ContactPlane, -1);
			collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);
			float radius = TargetMinDistance.SumExtraRadius;
			bool found =
				collisionSolver.FindFirstTimeForCollisionValue(TargetMinDistance.GetCollisionDistance() + radius,
					MinDistanceSettings.Instance.RealCollisionDistance + radius * 0.5f,
					CurrentTime, MaxTime,
					firstMatrixCache, secondMatrixCache, null, ref EventTimeOut);
			if (found)
			{
				EventTypeOut = CollisionType.PointPointCollision;
			}
		}
		{
			FixedArray2<float> deviation = default;
			float negativeMaxSafeSValue;
			{
				float maxPointDistance = TargetMinDistance.GetLength();
				maxPointDistance += this.WorstCaseSpeed * (EventTimeOut - CurrentTime);

				float firstSpeed = firstPointObject.FastLength() * firstCore.AbsoluteOmega + firstCore.CurrentSpeed;
				float secondSpeed = secondPointObject.FastLength() * secondCore.AbsoluteOmega + secondCore.CurrentSpeed;
				deviation[0] = firstSpeed + secondSpeed + maxPointDistance * secondCore.AbsoluteOmega;
				deviation[1] = firstSpeed + secondSpeed + maxPointDistance * firstCore.AbsoluteOmega;

				float objectRadius = (firstLedgeCache.GetCore().UpperLimitRadius > secondLedgeCache.GetCore().UpperLimitRadius) ? firstLedgeCache.GetCore().UpperLimitRadius : secondLedgeCache.GetCore().UpperLimitRadius;
				float squaredCollisionDistance = TargetMinDistance.GetCollisionDistance();
				squaredCollisionDistance *= squaredCollisionDistance;
				negativeMaxSafeSValue = -((maxPointDistance * maxPointDistance < squaredCollisionDistance) ? maxPointDistance * maxPointDistance : squaredCollisionDistance) * 0.5f / objectRadius;
			}

			FixedArray2<MatrixCache> matrixCaches = default;
			matrixCaches[0] = firstMatrixCache;
			matrixCaches[1] = secondMatrixCache;

			FixedArray2<LedgePointCache> ledgeCaches = default;
			ledgeCaches[0] = firstLedgeCache;
			ledgeCaches[1] = secondLedgeCache;

			FixedArray2<CompactEdge> points = default;
			points[0] = firstPoint;
			points[1] = secondPoint;

			for (int pointIndex = 0; pointIndex < 2; pointIndex++)
			{
				CompactEdge otherPoint = points[1 - pointIndex];

				ref readonly FloatPoint pointObject = ref pointsObject[pointIndex];
				ref readonly FloatPoint otherPointObject = ref pointsObject[1 - pointIndex];

				EdgeProjectionSolver projectionSolver = new EdgeProjectionSolver();
				projectionSolver.PointObject.Set(in pointObject);
				projectionSolver.EdgeStartObject.Set(in otherPointObject);
				projectionSolver.SetMaxDeviation(deviation[pointIndex]);

				for (CompactEdge neighborEdge = otherPoint.GetPrevious().GetOpposite(); ; neighborEdge = neighborEdge.GetPrevious().GetOpposite())
				{
					ref readonly FloatPoint neighborEndObject = ref CompactLedgeSolver.GetObjectCoordinates(neighborEdge.GetNext(), ledgeCaches[1 - pointIndex]);

					projectionSolver.EdgeDirectionObject.Subtract(in neighborEndObject, in otherPointObject);
					float squaredLength = projectionSolver.EdgeDirectionObject.SquaredLength();
					float inverseLength = FloatMath.InverseSqrt(squaredLength);
					projectionSolver.EdgeDirectionObject.Multiply(inverseLength);

					float sectorChangeThreshold = negativeMaxSafeSValue * squaredLength * inverseLength;

					if (projectionSolver.FindFirstTimeForValue(sectorChangeThreshold, CurrentTime, EventTimeOut, 0,
						matrixCaches[pointIndex], matrixCaches[1 - pointIndex], null, ref EventTimeOut))
					{
						EventTypeOut = CollisionType.PointPointToPointEdge;
					}
					if (neighborEdge == otherPoint) break;
				}
			}
		}
	}

	protected void CalculateNextEventBallPoint(Ball ball, CompactEdge point,
		ObjectCache ballObjectCache,
		LedgePointCache pointLedgeCache)
	{
		MatrixCache ballMatrixCache = new MatrixCache(ballObjectCache);
		MatrixCache pointMatrixCache = new MatrixCache(pointLedgeCache.CacheObject);

		Core ballCore = ball.GetCore();
		Core pointCore = pointLedgeCache.GetCore();

		EventTimeOut = MaxTime;

		FloatPoint ballCenterObject = default; ballCenterObject.SetToZero();
		ref readonly FloatPoint pointObject = ref CompactLedgeSolver.GetObjectCoordinates(point, pointLedgeCache);

		{
			TwoPointDistanceSolver collisionSolver = new TwoPointDistanceSolver();
			collisionSolver.FirstPointObject.Set(in ballCenterObject);
			collisionSolver.SecondPointObject.Set(in pointObject);

			collisionSolver.NormalizedDirectionWorldAtStart.SetMultiple(in TargetMinDistance.ContactPlane, -1);

			collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);
			float radius = TargetMinDistance.SumExtraRadius;
			bool found =
				collisionSolver.FindFirstTimeForCollisionValue(TargetMinDistance.GetCollisionDistance() + radius,
					MinDistanceSettings.Instance.RealCollisionDistance + radius * 0.5f,
					CurrentTime, MaxTime,
					ballMatrixCache, pointMatrixCache, null, ref EventTimeOut);
			if (found)
			{
				EventTypeOut = CollisionType.PointPointCollision;
			}
		}

		{
			float deviation;
			float negativeMaxSafeSValue;
			{
				float maxPointDistance = TargetMinDistance.GetLength();
				maxPointDistance += this.WorstCaseSpeed * (EventTimeOut - CurrentTime);

				float ballSpeed = ballCore.CurrentSpeed;
				float pointSpeed = pointObject.FastLength() * pointCore.AbsoluteOmega + pointCore.CurrentSpeed;
				deviation = ballSpeed + pointSpeed + maxPointDistance * pointCore.AbsoluteOmega;

				float inverseObjectDiameter = pointLedgeCache.GetCore().InverseObjectDiameter;
				float squaredCollisionDistance = TargetMinDistance.GetCollisionDistance();
				squaredCollisionDistance *= squaredCollisionDistance;
				negativeMaxSafeSValue = -((maxPointDistance * maxPointDistance < squaredCollisionDistance) ? maxPointDistance * maxPointDistance : squaredCollisionDistance) * inverseObjectDiameter;
			}

			{
				EdgeProjectionSolver projectionSolver = new EdgeProjectionSolver();
				projectionSolver.PointObject.Set(in ballCenterObject);
				projectionSolver.EdgeStartObject.Set(in pointObject);
				projectionSolver.SetMaxDeviation(deviation);

				for (CompactEdge neighborEdge = point.GetPrevious().GetOpposite(); ; neighborEdge = neighborEdge.GetPrevious().GetOpposite())
				{
					ref readonly FloatPoint neighborEndObject = ref CompactLedgeSolver.GetObjectCoordinates(neighborEdge.GetNext(), pointLedgeCache);

					projectionSolver.EdgeDirectionObject.Subtract(in neighborEndObject, in pointObject);
					float squaredLength = projectionSolver.EdgeDirectionObject.SquaredLength();
					float inverseLength = FloatMath.InverseSqrt(squaredLength);
					projectionSolver.EdgeDirectionObject.Multiply(inverseLength);
					float sectorChangeThreshold = negativeMaxSafeSValue * squaredLength * inverseLength;

					if (projectionSolver.FindFirstTimeForValue(sectorChangeThreshold, CurrentTime, EventTimeOut, 0,
						ballMatrixCache, pointMatrixCache, null, ref EventTimeOut))
					{
						EventTypeOut = CollisionType.PointPointToPointEdge;
					}
					if (neighborEdge == point) break;
				}
			}
		}
	}

	protected void CalculateNextEventBallBall(ObjectCache firstObjectCache,
		ObjectCache secondObjectCache)
	{
		MatrixCache firstMatrixCache = new MatrixCache(firstObjectCache);
		MatrixCache secondMatrixCache = new MatrixCache(secondObjectCache);

		EventTimeOut = MaxTime;

		ref readonly FloatPoint firstCenterWorld = ref firstObjectCache.WorldFromObject.GetPosition();
		ref readonly FloatPoint secondCenterWorld = ref secondObjectCache.WorldFromObject.GetPosition();

		{
			TwoPointDistanceSolver collisionSolver = new TwoPointDistanceSolver();
			collisionSolver.FirstPointObject.SetToZero();
			collisionSolver.SecondPointObject.SetToZero();
			collisionSolver.NormalizedDirectionWorldAtStart.Subtract(in secondCenterWorld, in firstCenterWorld);
			collisionSolver.NormalizedDirectionWorldAtStart.Normalize();

			collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);
			float radius = TargetMinDistance.SumExtraRadius;
			bool found =
				collisionSolver.FindFirstTimeForCollisionValue(TargetMinDistance.GetCollisionDistance() + radius,
					MinDistanceSettings.Instance.RealCollisionDistance + radius * 0.5f,
					CurrentTime, MaxTime,
					firstMatrixCache, secondMatrixCache, null, ref EventTimeOut);
			if (found)
			{
				EventTypeOut = CollisionType.PointPointCollision;
			}
		}
	}

	protected void CalculateNextEventPointEdge(CompactEdge point,
		CompactEdge edge,
		LedgePointCache pointLedgeCache,
		LedgePointCache edgeLedgeCache)
	{
		MatrixCache pointMatrixCache = new MatrixCache(pointLedgeCache.CacheObject);
		MatrixCache edgeMatrixCache = new MatrixCache(edgeLedgeCache.CacheObject);

		float sumAbsoluteOmega;
		Core pointCore = pointLedgeCache.GetCore();
		Core edgeCore = edgeLedgeCache.GetCore();
		sumAbsoluteOmega = pointCore.AbsoluteOmega + edgeCore.AbsoluteOmega;

		EventTimeOut = MaxTime;

		ref readonly FloatPoint pointObject = ref CompactLedgeSolver.GetObjectCoordinates(point, pointLedgeCache);

		{
			PointEdgeCollisionSolver collisionSolver = new PointEdgeCollisionSolver();
			ref readonly FloatPoint edgeStartObject = ref CompactLedgeSolver.GetObjectCoordinates(edge, edgeLedgeCache);
			ref readonly FloatPoint edgeEndObject = ref CompactLedgeSolver.GetObjectCoordinates(edge.GetNext(), edgeLedgeCache);

			collisionSolver.PointObject.Set(in pointObject);
			collisionSolver.EdgeStartObject.Set(in edgeStartObject);
			collisionSolver.EdgeDirectionObject.Subtract(in edgeEndObject, in edgeStartObject);
			collisionSolver.EdgeDirectionObject.Normalize();
			collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);
			float radius = TargetMinDistance.SumExtraRadius;
			collisionSolver.PlaneOffset = 0.5f * (TargetMinDistance.GetCollisionDistance() + radius);

			{
				FloatPoint pointWorld = default;
				FloatPoint edgeStartWorld = default;
				FloatPoint edgeDirectionWorld = default;
				pointLedgeCache.GetObjectCache().TransformPositionToWorldCoords(in collisionSolver.PointObject, ref pointWorld);
				edgeLedgeCache.GetObjectCache().TransformPositionToWorldCoords(in collisionSolver.EdgeStartObject, ref edgeStartWorld);
				edgeLedgeCache.GetObjectCache().TransformVectorToWorldCoords(in collisionSolver.EdgeDirectionObject, ref edgeDirectionWorld);

				FloatPoint pointToEdgeStart = default;
				pointToEdgeStart.Subtract(in edgeStartWorld, in pointWorld);
				FloatPoint crossProduct = default;
				crossProduct.CalculateCrossProduct(in pointToEdgeStart, in edgeDirectionWorld);

				edgeLedgeCache.GetObjectCache().TransformVectorToObjectCoords(in crossProduct, ref collisionSolver.EdgePerpendicularObject);
				collisionSolver.EdgePerpendicularObject.Normalize();
			}

			bool found =
				collisionSolver.FindFirstTimeForCollisionValue(TargetMinDistance.GetCollisionDistance() + radius,
					MinDistanceSettings.Instance.RealCollisionDistance + radius * 0.9f,
					CurrentTime, MaxTime,
					pointMatrixCache, edgeMatrixCache, null, ref EventTimeOut);
			if (found)
			{
				EventTypeOut = CollisionType.PointEdgeCollision;
			}
		}

		{
			PointFaceCollisionSolver pointFaceSolver = new PointFaceCollisionSolver();
			pointFaceSolver.SetMaxDeviation(this.WorstCaseSpeed);

			pointFaceSolver.PointObject.Set(in pointObject);

			FixedArray2<CompactEdge> faces = default;
			faces[0] = edge;
			faces[1] = edge.GetOpposite();

			int faceIndex;
			for (faceIndex = 0; faceIndex <= 1; faceIndex++)
			{
				CompactEdge face = faces[faceIndex];
				FloatPoint faceEdgeDirection = default;
				ref readonly FloatPoint faceStartObject = ref CompactLedgeSolver.GetObjectCoordinates(face, edgeLedgeCache);
				ref readonly FloatPoint faceNextObject = ref CompactLedgeSolver.GetObjectCoordinates(face.GetNext(), edgeLedgeCache);
				ref readonly FloatPoint facePreviousObject = ref CompactLedgeSolver.GetObjectCoordinates(face.GetPrevious(), edgeLedgeCache);
				faceEdgeDirection.Subtract(in faceNextObject, in faceStartObject);
				FloatPoint faceHesse = default;
				faceHesse.SetPerpendicularToThreePoints(in faceStartObject, in facePreviousObject, in faceNextObject);
				pointFaceSolver.HesseOfAreaObject.CalculateCrossProduct(in faceEdgeDirection, in faceHesse);
				pointFaceSolver.HesseOfAreaObject.Normalize();

				pointFaceSolver.PointOfAreaObject.Set(in faceStartObject);

				float sectorChangeThreshold = -MinDistanceSettings.Instance.MinDistanceChangeForceDistance;
				bool foundFlag =
					pointFaceSolver.FindFirstTimeForValue(sectorChangeThreshold, CurrentTime, EventTimeOut, 0,
						pointMatrixCache, edgeMatrixCache, null, ref EventTimeOut);
				if (foundFlag)
				{
					EventTypeOut = CollisionType.PointEdgeToPointFace;
				}
			}
		}

		float currentDistance = TargetMinDistance.GetLength();
		float maxDeviation;
		{
			float minPossibleDistance = currentDistance - this.WorstCaseSpeed * (EventTimeOut - CurrentTime);
			if (minPossibleDistance < NumericLimits.WorldResolution) minPossibleDistance = NumericLimits.WorldResolution;

			ref readonly FloatPoint pointRadiusVector = ref pointObject;
			float pointSpeed = pointRadiusVector.FastLength() * pointCore.AbsoluteOmega + pointLedgeCache.GetCore().CurrentSpeed;
			float edgeSpeed = edgeLedgeCache.GetCore().MaxSurfaceRotationSpeed * edgeCore.AbsoluteOmega + edgeLedgeCache.GetCore().CurrentSpeed;
			maxDeviation = (pointSpeed + edgeSpeed) / minPossibleDistance + sumAbsoluteOmega;
		}

		{
			PointEdgeToEdgeEdgeSolver edgeEdgeSolver = new PointEdgeToEdgeEdgeSolver();
			ref readonly FloatPoint edgeStartObject = ref CompactLedgeSolver.GetObjectCoordinates(edge, edgeLedgeCache);
			ref readonly FloatPoint edgeEndObject = ref CompactLedgeSolver.GetObjectCoordinates(edge.GetNext(), edgeLedgeCache);

			edgeEdgeSolver.PointObject.Set(in pointObject);
			edgeEdgeSolver.EdgeStartObject.Set(in edgeStartObject);
			edgeEdgeSolver.EdgeDirectionObject.Subtract(in edgeEndObject, in edgeStartObject);
			edgeEdgeSolver.EdgeDirectionObject.Normalize();
			edgeEdgeSolver.SetMaxDeviation(maxDeviation);
			float distance;
			float collisionDistance = TargetMinDistance.GetCollisionDistance();
			if (currentDistance < collisionDistance)
			{
				distance = currentDistance;
			}
			else
			{
				distance = collisionDistance;
			}
			float sectorChangeThreshold = -0.3f * distance * (edgeLedgeCache.GetCore().InverseObjectDiameter * 2.0f);

			for (CompactEdge neighborEdge = point.GetPrevious().GetOpposite(); ; neighborEdge = neighborEdge.GetPrevious().GetOpposite())
			{
				ref readonly FloatPoint neighborEndObject = ref CompactLedgeSolver.GetObjectCoordinates(neighborEdge.GetNext(), pointLedgeCache);

				edgeEdgeSolver.NeighborEdgeDirectionObject.Subtract(in neighborEndObject, in pointObject);
				edgeEdgeSolver.NeighborEdgeDirectionObject.Normalize();

				bool foundFlag =
					edgeEdgeSolver.FindFirstTimeForValue(sectorChangeThreshold, CurrentTime, EventTimeOut, 0,
						pointMatrixCache, edgeMatrixCache, null, ref EventTimeOut);
				if (foundFlag)
				{
					EventTypeOut = CollisionType.PointEdgeToEdgeEdge;
				}
				if (neighborEdge == point) break;
			}
		}
	}

	protected void CalculateNextEventBallEdge(CompactEdge edge,
		ObjectCache ballObjectCache,
		LedgePointCache edgeLedgeCache)
	{
		MatrixCache ballMatrixCache = new MatrixCache(ballObjectCache);
		MatrixCache edgeMatrixCache = new MatrixCache(edgeLedgeCache.CacheObject);

		EventTimeOut = MaxTime;

		FloatPoint ballCenterObject = default; ballCenterObject.SetToZero();

		{
			PointEdgeCollisionSolver collisionSolver = new PointEdgeCollisionSolver();
			ref readonly FloatPoint edgeStartObject = ref CompactLedgeSolver.GetObjectCoordinates(edge, edgeLedgeCache);
			ref readonly FloatPoint edgeEndObject = ref CompactLedgeSolver.GetObjectCoordinates(edge.GetNext(), edgeLedgeCache);

			collisionSolver.PointObject.Set(in ballCenterObject);
			collisionSolver.EdgeStartObject.Set(in edgeStartObject);
			collisionSolver.EdgeDirectionObject.Subtract(in edgeEndObject, in edgeStartObject);
			collisionSolver.EdgeDirectionObject.Normalize();
			collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);
			float radius = TargetMinDistance.SumExtraRadius;
			collisionSolver.PlaneOffset = 0.5f * (TargetMinDistance.GetCollisionDistance() + radius);

			{
				FloatPoint edgeStartWorld = default;
				FloatPoint edgeDirectionWorld = default;
				ref readonly FloatPoint ballCenterWorld = ref ballObjectCache.WorldFromObject.GetPosition();

				edgeLedgeCache.GetObjectCache().TransformPositionToWorldCoords(in collisionSolver.EdgeStartObject, ref edgeStartWorld);
				edgeLedgeCache.GetObjectCache().TransformVectorToWorldCoords(in collisionSolver.EdgeDirectionObject, ref edgeDirectionWorld);

				FloatPoint ballToEdgeStart = default;
				ballToEdgeStart.Subtract(in edgeStartWorld, in ballCenterWorld);
				FloatPoint crossProduct = default;
				crossProduct.CalculateCrossProduct(in ballToEdgeStart, in edgeDirectionWorld);

				edgeLedgeCache.GetObjectCache().TransformVectorToObjectCoords(in crossProduct, ref collisionSolver.EdgePerpendicularObject);
				collisionSolver.EdgePerpendicularObject.Normalize();
			}

			bool found =
				collisionSolver.FindFirstTimeForCollisionValue(TargetMinDistance.GetCollisionDistance() + radius,
					MinDistanceSettings.Instance.RealCollisionDistance + radius * 0.9f,
					CurrentTime, MaxTime,
					ballMatrixCache, edgeMatrixCache, null, ref EventTimeOut);
			if (found)
			{
				EventTypeOut = CollisionType.PointEdgeCollision;
			}
		}

		{
			PointFaceCollisionSolver pointFaceSolver = new PointFaceCollisionSolver();
			pointFaceSolver.SetMaxDeviation(this.WorstCaseSpeed);

			pointFaceSolver.PointObject.Set(in ballCenterObject);

			FixedArray2<CompactEdge> faces = default;
			faces[0] = edge;
			faces[1] = edge.GetOpposite();

			int faceIndex;
			for (faceIndex = 0; faceIndex <= 1; faceIndex++)
			{
				CompactEdge face = faces[faceIndex];
				FloatPoint faceEdgeDirection = default;
				ref readonly FloatPoint faceStartObject = ref CompactLedgeSolver.GetObjectCoordinates(face, edgeLedgeCache);
				ref readonly FloatPoint faceNextObject = ref CompactLedgeSolver.GetObjectCoordinates(face.GetNext(), edgeLedgeCache);
				ref readonly FloatPoint facePreviousObject = ref CompactLedgeSolver.GetObjectCoordinates(face.GetPrevious(), edgeLedgeCache);
				faceEdgeDirection.Subtract(in faceNextObject, in faceStartObject);
				FloatPoint faceHesse = default;
				faceHesse.SetPerpendicularToThreePoints(in faceStartObject, in facePreviousObject, in faceNextObject);
				pointFaceSolver.HesseOfAreaObject.CalculateCrossProduct(in faceEdgeDirection, in faceHesse);
				pointFaceSolver.HesseOfAreaObject.Normalize();

				pointFaceSolver.PointOfAreaObject.Set(in faceStartObject);

				float sectorChangeThreshold = -MinDistanceSettings.Instance.MinDistanceChangeForceDistance;
				bool foundFlag =
					pointFaceSolver.FindFirstTimeForValue(sectorChangeThreshold, CurrentTime, EventTimeOut, 0,
						ballMatrixCache, edgeMatrixCache, null, ref EventTimeOut);
				if (foundFlag)
				{
					EventTypeOut = CollisionType.PointEdgeToPointFace;
				}
			}
		}
	}

	protected static void NextEventBallPolygon(MinDistanceEventSolver eventSolver)
	{
		RealSynapse ballSynapse;
		RealSynapse polygonSynapse;
		ballSynapse = eventSolver.TargetMinDistance.GetSynapse(0);
		polygonSynapse = eventSolver.TargetMinDistance.GetSynapse(1);

		CompactEdge edge = polygonSynapse.Edge;
		Ball ball = ballSynapse.GetObject().ToBall();
		ObjectCache ballObjectCache = ball.GetCacheObject();
		LedgePointCache polygonLedgeCache = new LedgePointCache(polygonSynapse.GetObject().ToPolygon(), edge.GetCompactLedge());

		eventSolver.EventTypeOut = CollisionType.None;

		switch (polygonSynapse.GetStatus())
		{
			case SynapsePolygonStatus.Point:
				eventSolver.CalculateNextEventBallPoint(ball, edge, ballObjectCache, polygonLedgeCache);
				break;
			case SynapsePolygonStatus.Edge:
				eventSolver.CalculateNextEventBallEdge(edge, ballObjectCache, polygonLedgeCache);
				break;
			case SynapsePolygonStatus.Triangle:
				eventSolver.CalculateNextEventBallFace(edge, ballObjectCache, polygonLedgeCache);
				break;
			default:
				throw PhysicsLog.FatalError();
		}

		ballObjectCache.RemoveReference();
		polygonLedgeCache.RemoveReference();
	}

	protected static void NextEventBallBall(MinDistanceEventSolver eventSolver)
	{
		RealSynapse firstSynapse;
		RealSynapse secondSynapse;
		firstSynapse = eventSolver.TargetMinDistance.GetSynapse(0);
		secondSynapse = eventSolver.TargetMinDistance.GetSynapse(1);

		Ball firstBall = firstSynapse.GetObject().ToBall();
		Ball secondBall = secondSynapse.GetObject().ToBall();
		ObjectCache firstObjectCache = firstBall.GetCacheObject();
		ObjectCache secondObjectCache = secondBall.GetCacheObject();

		eventSolver.EventTypeOut = CollisionType.None;

		eventSolver.CalculateNextEventBallBall(firstObjectCache, secondObjectCache);

		firstObjectCache.RemoveReference();
		secondObjectCache.RemoveReference();
	}

	protected static void NextEventPolygonPolygon(MinDistanceEventSolver eventSolver)
	{
		RealSynapse firstSynapse, secondSynapse;
		firstSynapse = eventSolver.TargetMinDistance.GetSortedSynapse(0);
		secondSynapse = eventSolver.TargetMinDistance.GetSortedSynapse(1);

		CompactEdge firstEdge = firstSynapse.Edge;
		CompactEdge secondEdge = secondSynapse.Edge;

		LedgePointCache firstLedgeCache = new LedgePointCache(firstSynapse.GetObject().ToPolygon(), firstEdge.GetCompactLedge());
		LedgePointCache secondLedgeCache = new LedgePointCache(secondSynapse.GetObject().ToPolygon(), secondEdge.GetCompactLedge());

		eventSolver.EventTypeOut = CollisionType.None;

		switch (firstSynapse.GetStatus())
		{
			case SynapsePolygonStatus.Point:
				{
					switch (secondSynapse.GetStatus())
					{
						case SynapsePolygonStatus.Point:
							{
								eventSolver.CalculateNextEventPointPoint(firstEdge, secondEdge, firstLedgeCache, secondLedgeCache);
								break;
							}
						case SynapsePolygonStatus.Edge:
							{
								eventSolver.CalculateNextEventPointEdge(firstEdge, secondEdge, firstLedgeCache, secondLedgeCache);
								break;
							}
						case SynapsePolygonStatus.Triangle:
							{
								eventSolver.CalculateNextEventPointFace(firstEdge, secondEdge, firstLedgeCache, secondLedgeCache);
								break;
							}
						default:
							throw PhysicsLog.FatalError();
					}
					break;
				}
			case SynapsePolygonStatus.Edge:
				{
					switch (secondSynapse.GetStatus())
					{
						case SynapsePolygonStatus.Edge:
							{
								eventSolver.CalculateNextEventEdgeEdge(firstEdge, secondEdge, firstLedgeCache, secondLedgeCache);
								break;
							}
						default:
							throw PhysicsLog.FatalError();
					}
					break;
				}
			default:
				throw PhysicsLog.FatalError();
		}

		firstLedgeCache.RemoveReference();
		secondLedgeCache.RemoveReference();
	}

	protected static void NextEventIllegal(MinDistanceEventSolver eventSolver)
	{
		throw PhysicsLog.FatalError();
	}

	public static void InitializeEventFunctionTable()
	{
		for (int firstStatus = 0; firstStatus < (int)SynapsePolygonStatus.MaxLegal; firstStatus++)
		{
			for (int secondStatus = 0; secondStatus < (int)SynapsePolygonStatus.MaxLegal; secondStatus++)
			{
				EventFunctionTable[firstStatus, secondStatus] = NextEventIllegal;
			}
		}
		EventFunctionTable[(int)SynapsePolygonStatus.Point, (int)SynapsePolygonStatus.Point] = NextEventPolygonPolygon;
		EventFunctionTable[(int)SynapsePolygonStatus.Point, (int)SynapsePolygonStatus.Edge] = NextEventPolygonPolygon;
		EventFunctionTable[(int)SynapsePolygonStatus.Point, (int)SynapsePolygonStatus.Triangle] = NextEventPolygonPolygon;
		EventFunctionTable[(int)SynapsePolygonStatus.Point, (int)SynapsePolygonStatus.Ball] = NextEventIllegal;

		EventFunctionTable[(int)SynapsePolygonStatus.Edge, (int)SynapsePolygonStatus.Point] = NextEventIllegal;
		EventFunctionTable[(int)SynapsePolygonStatus.Edge, (int)SynapsePolygonStatus.Edge] = NextEventPolygonPolygon;
		EventFunctionTable[(int)SynapsePolygonStatus.Edge, (int)SynapsePolygonStatus.Triangle] = NextEventIllegal;
		EventFunctionTable[(int)SynapsePolygonStatus.Edge, (int)SynapsePolygonStatus.Ball] = NextEventIllegal;

		EventFunctionTable[(int)SynapsePolygonStatus.Triangle, (int)SynapsePolygonStatus.Point] = NextEventIllegal;
		EventFunctionTable[(int)SynapsePolygonStatus.Triangle, (int)SynapsePolygonStatus.Edge] = NextEventIllegal;
		EventFunctionTable[(int)SynapsePolygonStatus.Triangle, (int)SynapsePolygonStatus.Triangle] = NextEventIllegal;
		EventFunctionTable[(int)SynapsePolygonStatus.Triangle, (int)SynapsePolygonStatus.Ball] = NextEventIllegal;

		EventFunctionTable[(int)SynapsePolygonStatus.Ball, (int)SynapsePolygonStatus.Point] = NextEventBallPolygon;
		EventFunctionTable[(int)SynapsePolygonStatus.Ball, (int)SynapsePolygonStatus.Edge] = NextEventBallPolygon;
		EventFunctionTable[(int)SynapsePolygonStatus.Ball, (int)SynapsePolygonStatus.Triangle] = NextEventBallPolygon;
		EventFunctionTable[(int)SynapsePolygonStatus.Ball, (int)SynapsePolygonStatus.Ball] = NextEventBallBall;
	}
}
