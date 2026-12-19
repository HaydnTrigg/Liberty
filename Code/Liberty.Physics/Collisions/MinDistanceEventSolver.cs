using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;
using System.Diagnostics;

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

	public void CalculateTimeOfNextEvent()
	{
		switch (TargetMinDistance.GetSortedSynapse(0).Status, TargetMinDistance.GetSortedSynapse(1).Status)
		{
		case (SynapsePolygonStatus.Point, SynapsePolygonStatus.Point or SynapsePolygonStatus.Edge or SynapsePolygonStatus.Triangle) or (SynapsePolygonStatus.Edge, SynapsePolygonStatus.Edge):
			NextEventPolygonPolygon(this);
			break;

		case (SynapsePolygonStatus.Ball, SynapsePolygonStatus.Point or SynapsePolygonStatus.Edge or SynapsePolygonStatus.Triangle):
			NextEventBallPolygon(this);
			break;

		case (SynapsePolygonStatus.Ball, SynapsePolygonStatus.Ball):
			NextEventBallBall(this);
			break;

		default:
			throw new UnreachableException();
		}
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

		collisionSolver.PointObject.Set(in CompactLedgeSolver.GetObjectCoordinates(point, pointLedgeCache));
		collisionSolver.PointOfAreaObject.Set(in CompactLedgeSolver.GetObjectCoordinates(face, faceLedgeCache));

		CompactLedgeSolver.CalculateObjectHesseNotNormalized(face, faceLedgeCache.CompactLedge, ref collisionSolver.HesseOfAreaObject);
		collisionSolver.HesseOfAreaObject.Normalize();

		collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);

		float radius = TargetMinDistance.SumExtraRadius;
		float securityDistance = TargetMinDistance.CollisionDistance + radius;
		float realCollisionDistance = MinDistanceSettings.Instance.RealCollisionDistance + 0.5f * radius;
		float currentLength = TargetMinDistance.Length + radius;
		bool result = collisionSolver.FindFirstTimeForCollisionValue(securityDistance, realCollisionDistance, CurrentTime, EventTimeOut,
			pointMatrixCache, faceMatrixCache, currentLength, ref EventTimeOut);
		if (result)
		{
			EventTypeOut = CollisionType.PointFaceCollision;
		}

		PointFaceToNeighborSolver neighborSolver = new PointFaceToNeighborSolver();

		neighborSolver.HesseOfAreaObject = collisionSolver.HesseOfAreaObject;
		float sectorChangeThreshold;
		float realDistance = (TargetMinDistance.CollisionDistance < TargetMinDistance.Length) ? TargetMinDistance.CollisionDistance : TargetMinDistance.Length;
		realDistance += TargetMinDistance.SumExtraRadius * 0.1f;
		sectorChangeThreshold = -MinDistanceSettings.Instance.MinDistanceChangeForceDistance * faceLedgeCache.OwnerObject.PhysicalCore.InverseObjectDiameter;
		sectorChangeThreshold *= realDistance;
		sectorChangeThreshold /= TargetMinDistance.CollisionDistance;
		FloatPoint faceHesseWorld = default;
		FloatPoint faceHesseInPointObject = default;
		faceLedgeCache.CacheObject.WorldFromObject.TransformVector(in neighborSolver.HesseOfAreaObject, ref faceHesseWorld);
		pointLedgeCache.CacheObject.WorldFromObject.InverseTransformVector(in faceHesseWorld, ref faceHesseInPointObject);

		neighborSolver.SetMaxDeviation(maxRotationSpeed + NumericLimits.DoubleEpsilon);
		float maxGradientChange = neighborSolver.MaxDeviation * (EventTimeOut - CurrentTime);

		ref readonly FloatPoint pointObject = ref CompactLedgeSolver.GetObjectCoordinates(point, pointLedgeCache);
		for (CompactEdge neighborEdge = point.Previous.Opposite; ; neighborEdge = neighborEdge.Previous.Opposite)
		{
			ref readonly FloatPoint neighborPointObject = ref CompactLedgeSolver.GetObjectCoordinates(neighborEdge.Next, pointLedgeCache);
			FloatPoint neighborDirectionObject = neighborPointObject - pointObject;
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
		collisionSolver.PointObject.SetToZero();
		collisionSolver.PointOfAreaObject.Set(in CompactLedgeSolver.GetObjectCoordinates(face, faceLedgeCache));

		CompactLedgeSolver.CalculateObjectHesseNotNormalized(face, faceLedgeCache.CompactLedge, ref collisionSolver.HesseOfAreaObject);
		collisionSolver.HesseOfAreaObject.Normalize();
		collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);

		float radius = TargetMinDistance.SumExtraRadius;
		float securityDistance = TargetMinDistance.CollisionDistance + radius;
		float realCollisionDistance = MinDistanceSettings.Instance.RealCollisionDistance + 0.5f * radius;
		float currentLength = TargetMinDistance.Length + radius;

		bool result = collisionSolver.FindFirstTimeForCollisionValue(securityDistance, realCollisionDistance, CurrentTime, MaxTime,
			ballMatrixCache, faceMatrixCache, currentLength, ref EventTimeOut);
		if (result)
		{
			EventTypeOut = CollisionType.PointFaceCollision;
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
		Core firstCore = firstLedgeCache.OwnerObject.PhysicalCore;
		Core secondCore = secondLedgeCache.OwnerObject.PhysicalCore;
		sumAbsoluteOmega = firstCore.AbsoluteOmega + secondCore.AbsoluteOmega;

		EventTimeOut = MaxTime;
		int side;

		ref readonly FloatPoint firstEdgeStart = ref CompactLedgeSolver.GetObjectCoordinates(firstEdge, firstLedgeCache);
		ref readonly FloatPoint firstEdgeEnd = ref CompactLedgeSolver.GetObjectCoordinates(firstEdge.Next, firstLedgeCache);
		ref readonly FloatPoint secondEdgeStart = ref CompactLedgeSolver.GetObjectCoordinates(secondEdge, secondLedgeCache);
		ref readonly FloatPoint secondEdgeEnd = ref CompactLedgeSolver.GetObjectCoordinates(secondEdge.Next, secondLedgeCache);

		collisionSolver.FirstEdgeDirectionObject.Subtract(in firstEdgeEnd, in firstEdgeStart);
		collisionSolver.FirstEdgeDirectionObject.Normalize();
		collisionSolver.SecondEdgeDirectionObject.Subtract(in secondEdgeEnd, in secondEdgeStart);
		collisionSolver.SecondEdgeDirectionObject.Normalize();

		collisionSolver.FirstEdgePointObject.Set(in firstEdgeStart);
		collisionSolver.SecondEdgePointObject.Set(in secondEdgeStart);
		collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);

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

		if (collisionSolver.FindFirstTimeForCollisionValue(TargetMinDistance.CollisionDistance, MinDistanceSettings.Instance.RealCollisionDistance,
				CurrentTime, EventTimeOut,
				firstMatrixCache, secondMatrixCache, null, ref EventTimeOut))
		{
			EventTypeOut = CollisionType.EdgeEdgeCollision;
		}

		EdgeEdgeParallelSolver parallelSolver = new EdgeEdgeParallelSolver();
		parallelSolver.FirstEdgeDirectionObject.Set(in collisionSolver.FirstEdgeDirectionObject);
		parallelSolver.SecondEdgeDirectionObject.Set(in collisionSolver.SecondEdgeDirectionObject);
		float deviation = sumAbsoluteOmega + sumAbsoluteOmega;
		parallelSolver.SetMaxDeviation(deviation + NumericLimits.DoubleEpsilon);
		if (parallelSolver.FindFirstTimeForValue(NumericLimits.DoubleEpsilon,
				CurrentTime, EventTimeOut, 0,
				firstMatrixCache, secondMatrixCache, null, ref EventTimeOut))
		{
			EventTypeOut = CollisionType.EdgeEdgeParallel;
		}

		FixedArray4<CompactEdge> faces = default;
		faces[0] = firstEdge.Opposite;
		faces[1] = firstEdge;
		faces[2] = secondEdge.Opposite;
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
			CompactLedgeSolver.CalculateObjectHesseNotNormalized(face, ledgeCaches[3 - caseIndex].CompactLedge, ref edgeFaceSolver.HesseOfAreaObject);
			edgeFaceSolver.HesseOfAreaObject.Normalize();

			MatrixCache edgeMatrixCache = matrixCaches[caseIndex];
			MatrixCache faceMatrixCache = matrixCaches[3 - caseIndex];

			float sectorChangeThreshold = -MinDistanceSettings.Instance.MinDistanceChangeForceDistance * edgeMatrixCache.Core.InverseObjectDiameter;
			if (edgeFaceSolver.FindFirstTimeForValue(sectorChangeThreshold,
				CurrentTime, EventTimeOut, 0,
				edgeMatrixCache, faceMatrixCache, null, ref EventTimeOut))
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

		Core firstCore = firstLedgeCache.OwnerObject.PhysicalCore;
		Core secondCore = secondLedgeCache.OwnerObject.PhysicalCore;

		EventTimeOut = MaxTime;
		FixedArray2<FloatPoint> pointsObject = default;
		ref readonly FloatPoint firstPointObject = ref CompactLedgeSolver.GetObjectCoordinates(firstPoint, firstLedgeCache);
		ref readonly FloatPoint secondPointObject = ref CompactLedgeSolver.GetObjectCoordinates(secondPoint, secondLedgeCache);
		pointsObject[0] = firstPointObject;
		pointsObject[1] = secondPointObject;
		TwoPointDistanceSolver collisionSolver = new TwoPointDistanceSolver();
		collisionSolver.FirstPointObject.Set(in firstPointObject);
		collisionSolver.SecondPointObject.Set(in secondPointObject);

		collisionSolver.NormalizedDirectionWorldAtStart.SetMultiple(in TargetMinDistance.ContactPlane, -1);
		collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);
		float radius = TargetMinDistance.SumExtraRadius;
		if (collisionSolver.FindFirstTimeForCollisionValue(TargetMinDistance.CollisionDistance + radius,
				MinDistanceSettings.Instance.RealCollisionDistance + radius * 0.5f,
				CurrentTime, MaxTime,
				firstMatrixCache, secondMatrixCache, null, ref EventTimeOut))
		{
			EventTypeOut = CollisionType.PointPointCollision;
		}
		FixedArray2<float> deviation = default;
		float negativeMaxSafeSValue;
		float maxPointDistance = TargetMinDistance.Length;
		maxPointDistance += this.WorstCaseSpeed * (EventTimeOut - CurrentTime);

		float firstSpeed = firstPointObject.FastLength() * firstCore.AbsoluteOmega + firstCore.CurrentSpeed;
		float secondSpeed = secondPointObject.FastLength() * secondCore.AbsoluteOmega + secondCore.CurrentSpeed;
		deviation[0] = firstSpeed + secondSpeed + maxPointDistance * secondCore.AbsoluteOmega;
		deviation[1] = firstSpeed + secondSpeed + maxPointDistance * firstCore.AbsoluteOmega;

		float objectRadius = (firstLedgeCache.OwnerObject.PhysicalCore.UpperLimitRadius > secondLedgeCache.OwnerObject.PhysicalCore.UpperLimitRadius) ? firstLedgeCache.OwnerObject.PhysicalCore.UpperLimitRadius : secondLedgeCache.OwnerObject.PhysicalCore.UpperLimitRadius;
		float squaredCollisionDistance = TargetMinDistance.CollisionDistance;
		squaredCollisionDistance *= squaredCollisionDistance;
		negativeMaxSafeSValue = -((maxPointDistance * maxPointDistance < squaredCollisionDistance) ? maxPointDistance * maxPointDistance : squaredCollisionDistance) * 0.5f / objectRadius;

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

			for (CompactEdge neighborEdge = otherPoint.Previous.Opposite; ; neighborEdge = neighborEdge.Previous.Opposite)
			{
				ref readonly FloatPoint neighborEndObject = ref CompactLedgeSolver.GetObjectCoordinates(neighborEdge.Next, ledgeCaches[1 - pointIndex]);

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

	protected void CalculateNextEventBallPoint(Ball ball, CompactEdge point,
		ObjectCache ballObjectCache,
		LedgePointCache pointLedgeCache)
	{
		MatrixCache ballMatrixCache = new MatrixCache(ballObjectCache);
		MatrixCache pointMatrixCache = new MatrixCache(pointLedgeCache.CacheObject);

		Core ballCore = ball.PhysicalCore;
		Core pointCore = pointLedgeCache.OwnerObject.PhysicalCore;

		EventTimeOut = MaxTime;

		FloatPoint ballCenterObject = default; ballCenterObject.SetToZero();
		ref readonly FloatPoint pointObject = ref CompactLedgeSolver.GetObjectCoordinates(point, pointLedgeCache);

		TwoPointDistanceSolver collisionSolver = new TwoPointDistanceSolver();
		collisionSolver.FirstPointObject.Set(in ballCenterObject);
		collisionSolver.SecondPointObject.Set(in pointObject);

		collisionSolver.NormalizedDirectionWorldAtStart.SetMultiple(in TargetMinDistance.ContactPlane, -1);

		collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);
		float radius = TargetMinDistance.SumExtraRadius;
		if (collisionSolver.FindFirstTimeForCollisionValue(TargetMinDistance.CollisionDistance + radius,
				MinDistanceSettings.Instance.RealCollisionDistance + radius * 0.5f,
				CurrentTime, MaxTime,
				ballMatrixCache, pointMatrixCache, null, ref EventTimeOut))
		{
			EventTypeOut = CollisionType.PointPointCollision;
		}

		float deviation;
		float negativeMaxSafeSValue;
		float maxPointDistance = TargetMinDistance.Length;
		maxPointDistance += this.WorstCaseSpeed * (EventTimeOut - CurrentTime);

		float ballSpeed = ballCore.CurrentSpeed;
		float pointSpeed = pointObject.FastLength() * pointCore.AbsoluteOmega + pointCore.CurrentSpeed;
		deviation = ballSpeed + pointSpeed + maxPointDistance * pointCore.AbsoluteOmega;

		float inverseObjectDiameter = pointLedgeCache.OwnerObject.PhysicalCore.InverseObjectDiameter;
		float squaredCollisionDistance = TargetMinDistance.CollisionDistance;
		squaredCollisionDistance *= squaredCollisionDistance;
		negativeMaxSafeSValue = -((maxPointDistance * maxPointDistance < squaredCollisionDistance) ? maxPointDistance * maxPointDistance : squaredCollisionDistance) * inverseObjectDiameter;

		EdgeProjectionSolver projectionSolver = new EdgeProjectionSolver();
		projectionSolver.PointObject.Set(in ballCenterObject);
		projectionSolver.EdgeStartObject.Set(in pointObject);
		projectionSolver.SetMaxDeviation(deviation);

		for (CompactEdge neighborEdge = point.Previous.Opposite; ; neighborEdge = neighborEdge.Previous.Opposite)
		{
			ref readonly FloatPoint neighborEndObject = ref CompactLedgeSolver.GetObjectCoordinates(neighborEdge.Next, pointLedgeCache);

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

	protected void CalculateNextEventBallBall(ObjectCache firstObjectCache,
		ObjectCache secondObjectCache)
	{
		MatrixCache firstMatrixCache = new MatrixCache(firstObjectCache);
		MatrixCache secondMatrixCache = new MatrixCache(secondObjectCache);

		EventTimeOut = MaxTime;

		ref readonly FloatPoint firstCenterWorld = ref firstObjectCache.WorldFromObject.Translation;
		ref readonly FloatPoint secondCenterWorld = ref secondObjectCache.WorldFromObject.Translation;

		TwoPointDistanceSolver collisionSolver = new TwoPointDistanceSolver();
		collisionSolver.FirstPointObject.SetToZero();
		collisionSolver.SecondPointObject.SetToZero();
		collisionSolver.NormalizedDirectionWorldAtStart.Subtract(in secondCenterWorld, in firstCenterWorld);
		collisionSolver.NormalizedDirectionWorldAtStart.Normalize();

		collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);
		float radius = TargetMinDistance.SumExtraRadius;
		if (collisionSolver.FindFirstTimeForCollisionValue(TargetMinDistance.CollisionDistance + radius,
				MinDistanceSettings.Instance.RealCollisionDistance + radius * 0.5f,
				CurrentTime, MaxTime,
				firstMatrixCache, secondMatrixCache, null, ref EventTimeOut))
		{
			EventTypeOut = CollisionType.PointPointCollision;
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
		Core pointCore = pointLedgeCache.OwnerObject.PhysicalCore;
		Core edgeCore = edgeLedgeCache.OwnerObject.PhysicalCore;
		sumAbsoluteOmega = pointCore.AbsoluteOmega + edgeCore.AbsoluteOmega;

		EventTimeOut = MaxTime;

		ref readonly FloatPoint pointObject = ref CompactLedgeSolver.GetObjectCoordinates(point, pointLedgeCache);

		PointEdgeCollisionSolver collisionSolver = new PointEdgeCollisionSolver();
		ref readonly FloatPoint edgeStartObject = ref CompactLedgeSolver.GetObjectCoordinates(edge, edgeLedgeCache);
		ref readonly FloatPoint edgeEndObject = ref CompactLedgeSolver.GetObjectCoordinates(edge.Next, edgeLedgeCache);

		collisionSolver.PointObject.Set(in pointObject);
		collisionSolver.EdgeStartObject.Set(in edgeStartObject);
		collisionSolver.EdgeDirectionObject.Subtract(in edgeEndObject, in edgeStartObject);
		collisionSolver.EdgeDirectionObject.Normalize();
		collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);
		float radius = TargetMinDistance.SumExtraRadius;
		collisionSolver.PlaneOffset = 0.5f * (TargetMinDistance.CollisionDistance + radius);

		FloatPoint pointWorld = default;
		FloatPoint edgeStartWorld = default;
		FloatPoint edgeDirectionWorld = default;
		pointLedgeCache.CacheObject.TransformPositionToWorldCoords(in collisionSolver.PointObject, ref pointWorld);
		edgeLedgeCache.CacheObject.TransformPositionToWorldCoords(in collisionSolver.EdgeStartObject, ref edgeStartWorld);
		edgeLedgeCache.CacheObject.TransformVectorToWorldCoords(in collisionSolver.EdgeDirectionObject, ref edgeDirectionWorld);

		FloatPoint pointToEdgeStart = edgeStartWorld - pointWorld;
		FloatPoint crossProduct = default;
		crossProduct.CalculateCrossProduct(in pointToEdgeStart, in edgeDirectionWorld);

		edgeLedgeCache.CacheObject.TransformVectorToObjectCoords(in crossProduct, ref collisionSolver.EdgePerpendicularObject);
		collisionSolver.EdgePerpendicularObject.Normalize();

		if (collisionSolver.FindFirstTimeForCollisionValue(TargetMinDistance.CollisionDistance + radius,
				MinDistanceSettings.Instance.RealCollisionDistance + radius * 0.9f,
				CurrentTime, MaxTime,
				pointMatrixCache, edgeMatrixCache, null, ref EventTimeOut))
		{
			EventTypeOut = CollisionType.PointEdgeCollision;
		}

		PointFaceCollisionSolver pointFaceSolver = new PointFaceCollisionSolver();
		pointFaceSolver.SetMaxDeviation(this.WorstCaseSpeed);

		pointFaceSolver.PointObject.Set(in pointObject);

		FixedArray2<CompactEdge> faces = default;
		faces[0] = edge;
		faces[1] = edge.Opposite;

		int faceIndex;
		for (faceIndex = 0; faceIndex <= 1; faceIndex++)
		{
			CompactEdge face = faces[faceIndex];
			FloatPoint faceEdgeDirection = default;
			ref readonly FloatPoint faceStartObject = ref CompactLedgeSolver.GetObjectCoordinates(face, edgeLedgeCache);
			ref readonly FloatPoint faceNextObject = ref CompactLedgeSolver.GetObjectCoordinates(face.Next, edgeLedgeCache);
			ref readonly FloatPoint facePreviousObject = ref CompactLedgeSolver.GetObjectCoordinates(face.Previous, edgeLedgeCache);
			faceEdgeDirection.Subtract(in faceNextObject, in faceStartObject);
			FloatPoint faceHesse = default;
			faceHesse.SetPerpendicularToThreePoints(in faceStartObject, in facePreviousObject, in faceNextObject);
			pointFaceSolver.HesseOfAreaObject.CalculateCrossProduct(in faceEdgeDirection, in faceHesse);
			pointFaceSolver.HesseOfAreaObject.Normalize();

			pointFaceSolver.PointOfAreaObject.Set(in faceStartObject);

			if (pointFaceSolver.FindFirstTimeForValue(-MinDistanceSettings.Instance.MinDistanceChangeForceDistance, CurrentTime, EventTimeOut, 0,
					pointMatrixCache, edgeMatrixCache, null, ref EventTimeOut))
			{
				EventTypeOut = CollisionType.PointEdgeToPointFace;
			}
		}

		float currentDistance = TargetMinDistance.Length;
		float maxDeviation;
		float minPossibleDistance = currentDistance - this.WorstCaseSpeed * (EventTimeOut - CurrentTime);
		if (minPossibleDistance < NumericLimits.WorldResolution) minPossibleDistance = NumericLimits.WorldResolution;

		ref readonly FloatPoint pointRadiusVector = ref pointObject;
		float pointSpeed = pointRadiusVector.FastLength() * pointCore.AbsoluteOmega + pointLedgeCache.OwnerObject.PhysicalCore.CurrentSpeed;
		float edgeSpeed = edgeLedgeCache.OwnerObject.PhysicalCore.MaxSurfaceRotationSpeed * edgeCore.AbsoluteOmega + edgeLedgeCache.OwnerObject.PhysicalCore.CurrentSpeed;
		maxDeviation = (pointSpeed + edgeSpeed) / minPossibleDistance + sumAbsoluteOmega;

		PointEdgeToEdgeEdgeSolver edgeEdgeSolver = new PointEdgeToEdgeEdgeSolver();

		edgeEdgeSolver.PointObject.Set(in pointObject);
		edgeEdgeSolver.EdgeStartObject.Set(in edgeStartObject);
		edgeEdgeSolver.EdgeDirectionObject.Subtract(in edgeEndObject, in edgeStartObject);
		edgeEdgeSolver.EdgeDirectionObject.Normalize();
		edgeEdgeSolver.SetMaxDeviation(maxDeviation);
		float distance;
		float collisionDistance = TargetMinDistance.CollisionDistance;
		if (currentDistance < collisionDistance)
		{
			distance = currentDistance;
		}
		else
		{
			distance = collisionDistance;
		}
		float sectorChangeThreshold = -0.3f * distance * (edgeLedgeCache.OwnerObject.PhysicalCore.InverseObjectDiameter * 2.0f);

		for (CompactEdge neighborEdge = point.Previous.Opposite; ; neighborEdge = neighborEdge.Previous.Opposite)
		{
			ref readonly FloatPoint neighborEndObject = ref CompactLedgeSolver.GetObjectCoordinates(neighborEdge.Next, pointLedgeCache);

			edgeEdgeSolver.NeighborEdgeDirectionObject.Subtract(in neighborEndObject, in pointObject);
			edgeEdgeSolver.NeighborEdgeDirectionObject.Normalize();

			if (edgeEdgeSolver.FindFirstTimeForValue(sectorChangeThreshold, CurrentTime, EventTimeOut, 0,
					pointMatrixCache, edgeMatrixCache, null, ref EventTimeOut))
			{
				EventTypeOut = CollisionType.PointEdgeToEdgeEdge;
			}
			if (neighborEdge == point) break;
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

		PointEdgeCollisionSolver collisionSolver = new PointEdgeCollisionSolver();
		ref readonly FloatPoint edgeStartObject = ref CompactLedgeSolver.GetObjectCoordinates(edge, edgeLedgeCache);
		ref readonly FloatPoint edgeEndObject = ref CompactLedgeSolver.GetObjectCoordinates(edge.Next, edgeLedgeCache);

		collisionSolver.PointObject.Set(in ballCenterObject);
		collisionSolver.EdgeStartObject.Set(in edgeStartObject);
		collisionSolver.EdgeDirectionObject.Subtract(in edgeEndObject, in edgeStartObject);
		collisionSolver.EdgeDirectionObject.Normalize();
		collisionSolver.SetMaxDeviation(this.MaxCollisionSpeed);
		float radius = TargetMinDistance.SumExtraRadius;
		collisionSolver.PlaneOffset = 0.5f * (TargetMinDistance.CollisionDistance + radius);

		FloatPoint edgeStartWorld = default;
		FloatPoint edgeDirectionWorld = default;
		ref readonly FloatPoint ballCenterWorld = ref ballObjectCache.WorldFromObject.Translation;

		edgeLedgeCache.CacheObject.TransformPositionToWorldCoords(in collisionSolver.EdgeStartObject, ref edgeStartWorld);
		edgeLedgeCache.CacheObject.TransformVectorToWorldCoords(in collisionSolver.EdgeDirectionObject, ref edgeDirectionWorld);

		FloatPoint ballToEdgeStart = edgeStartWorld - ballCenterWorld;
		FloatPoint crossProduct = default;
		crossProduct.CalculateCrossProduct(in ballToEdgeStart, in edgeDirectionWorld);

		edgeLedgeCache.CacheObject.TransformVectorToObjectCoords(in crossProduct, ref collisionSolver.EdgePerpendicularObject);
		collisionSolver.EdgePerpendicularObject.Normalize();

		if (collisionSolver.FindFirstTimeForCollisionValue(TargetMinDistance.CollisionDistance + radius,
				MinDistanceSettings.Instance.RealCollisionDistance + radius * 0.9f,
				CurrentTime, MaxTime,
				ballMatrixCache, edgeMatrixCache, null, ref EventTimeOut))
		{
			EventTypeOut = CollisionType.PointEdgeCollision;
		}

		PointFaceCollisionSolver pointFaceSolver = new PointFaceCollisionSolver();
		pointFaceSolver.SetMaxDeviation(this.WorstCaseSpeed);

		pointFaceSolver.PointObject.Set(in ballCenterObject);

		FixedArray2<CompactEdge> faces = default;
		faces[0] = edge;
		faces[1] = edge.Opposite;

		int faceIndex;
		for (faceIndex = 0; faceIndex <= 1; faceIndex++)
		{
			CompactEdge face = faces[faceIndex];
			FloatPoint faceEdgeDirection = default;
			ref readonly FloatPoint faceStartObject = ref CompactLedgeSolver.GetObjectCoordinates(face, edgeLedgeCache);
			ref readonly FloatPoint faceNextObject = ref CompactLedgeSolver.GetObjectCoordinates(face.Next, edgeLedgeCache);
			ref readonly FloatPoint facePreviousObject = ref CompactLedgeSolver.GetObjectCoordinates(face.Previous, edgeLedgeCache);
			faceEdgeDirection.Subtract(in faceNextObject, in faceStartObject);
			FloatPoint faceHesse = default;
			faceHesse.SetPerpendicularToThreePoints(in faceStartObject, in facePreviousObject, in faceNextObject);
			pointFaceSolver.HesseOfAreaObject.CalculateCrossProduct(in faceEdgeDirection, in faceHesse);
			pointFaceSolver.HesseOfAreaObject.Normalize();

			pointFaceSolver.PointOfAreaObject.Set(in faceStartObject);

			if (pointFaceSolver.FindFirstTimeForValue(-MinDistanceSettings.Instance.MinDistanceChangeForceDistance, CurrentTime, EventTimeOut, 0,
					ballMatrixCache, edgeMatrixCache, null, ref EventTimeOut))
			{
				EventTypeOut = CollisionType.PointEdgeToPointFace;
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
		Ball ball = ballSynapse.LinkedObject.ToBall();
		ObjectCache ballObjectCache = ball.GetCacheObject();
		LedgePointCache polygonLedgeCache = new LedgePointCache(polygonSynapse.LinkedObject.ToPolygon(), edge.CompactLedge);

		eventSolver.EventTypeOut = CollisionType.None;

		switch (polygonSynapse.Status)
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
				throw new UnreachableException();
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

		Ball firstBall = firstSynapse.LinkedObject.ToBall();
		Ball secondBall = secondSynapse.LinkedObject.ToBall();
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

		LedgePointCache firstLedgeCache = new LedgePointCache(firstSynapse.LinkedObject.ToPolygon(), firstEdge.CompactLedge);
		LedgePointCache secondLedgeCache = new LedgePointCache(secondSynapse.LinkedObject.ToPolygon(), secondEdge.CompactLedge);

		eventSolver.EventTypeOut = CollisionType.None;

		switch (firstSynapse.Status, secondSynapse.Status)
		{
		case (SynapsePolygonStatus.Point, SynapsePolygonStatus.Point):
			eventSolver.CalculateNextEventPointPoint(firstEdge, secondEdge, firstLedgeCache, secondLedgeCache);
			break;

		case (SynapsePolygonStatus.Point, SynapsePolygonStatus.Edge):
			eventSolver.CalculateNextEventPointEdge(firstEdge, secondEdge, firstLedgeCache, secondLedgeCache);
			break;

		case (SynapsePolygonStatus.Point, SynapsePolygonStatus.Triangle):
			eventSolver.CalculateNextEventPointFace(firstEdge, secondEdge, firstLedgeCache, secondLedgeCache);
			break;

		case (SynapsePolygonStatus.Edge, SynapsePolygonStatus.Edge):
			eventSolver.CalculateNextEventEdgeEdge(firstEdge, secondEdge, firstLedgeCache, secondLedgeCache);
			break;

		default:
			throw new UnreachableException();
		}

		firstLedgeCache.RemoveReference();
		secondLedgeCache.RemoveReference();
	}

}
