using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class ContactPoint : ContactPointFast
{
	internal FrictionSystem? _frictionSystem;

	internal FrictionSystem FrictionSystem => _frictionSystem ?? throw new InvalidOperationException("The contact point is in no friction system.");

	internal LongTermImpactSolver GetContactInfo() { return _contactInfo ?? throw new InvalidOperationException("The contact point has no contact data yet."); }

	public FrictionSynapse GetSynapse(int index) { return _synapses[index]; }

	private void CalculatePointFaceFriction(in FloatPoint point,
		CompactEdge triangleEdge,
		LedgePointCache faceCache,
		LongTermImpactSolver info,
		ref FloatPoint contactDifference)
	{
		info.ContactPointWorldSpace.Set(in point);

		FloatPoint pointInFaceSpace = default;
		faceCache.GetObjectCache().TransformPositionToObjectCoords(in point, ref pointInFaceSpace);

		if (_breakStatus == ContactPointBreakStatus.NeedsRecheck)
		{
			_breakStatus = ContactPointBreakStatus.Normal;
			UnscaledQrResult qrResult = default;
			CompactLedgeSolver.CalculateUnscaledQrValuesInTriangleSpace(faceCache.GetCompactLedge(), triangleEdge, in pointInFaceSpace, ref qrResult);
			if (qrResult.IsOutside())
			{
				info.FrictionIsBroken = true;
			}
		}
		{
			FloatPoint faceHesseInFaceSpace = default;
			CompactLedgeSolver.CalculateObjectHesseNotNormalized(triangleEdge, faceCache.GetCompactLedge(), ref faceHesseInFaceSpace);
			faceHesseInFaceSpace.Multiply(_inverseTriangleDeterminant);

			FloatPoint faceHesseWorldSpace = default;
			faceCache.GetObjectCache().TransformVectorToWorldCoords(in faceHesseInFaceSpace, ref faceHesseWorldSpace);

			ref readonly FloatPoint faceStartInFaceSpace = ref CompactLedgeSolver.GetObjectCoordinates(triangleEdge, faceCache);
			ref readonly FloatPoint faceNextInFaceSpace = ref CompactLedgeSolver.GetObjectCoordinates(triangleEdge.GetNext(), faceCache);
			_lastGapLength = faceHesseInFaceSpace.DotProduct(in pointInFaceSpace) - faceHesseInFaceSpace.DotProduct(in faceStartInFaceSpace);
			info.SurfaceNormal.SetMultiple(in faceHesseWorldSpace, -1.0f);

			FloatPoint faceEdgeInFaceSpace = default;
			faceEdgeInFaceSpace.Subtract(in faceNextInFaceSpace, in faceStartInFaceSpace);
			faceCache.GetObjectCache().TransformVectorToWorldCoords(in faceEdgeInFaceSpace, ref info.FrictionSpanVectors[0]);
		}
	}

	private void CalculatePointPointFriction(in FloatPoint firstPoint, in FloatPoint secondPoint, LongTermImpactSolver info, ref FloatPoint contactDifference)
	{
		FloatPoint connection = default;
		connection.Subtract(in secondPoint, in firstPoint);
		_lastGapLength = connection.GetLengthAndNormalize();
		info.SurfaceNormal.Set(in connection);

		FloatPoint arbitraryAxis = default;

		if (info.SurfaceNormal.Coordinates[0] * info.SurfaceNormal.Coordinates[0] < 0.9f)
		{
			arbitraryAxis.Set(1, 0, 0);
		}
		else
		{
			arbitraryAxis.Set(0, 0, 1);
		}
		info.FrictionSpanVectors[0].CalculateCrossProductAndNormalize(in info.SurfaceNormal, in arbitraryAxis);
		info.ContactPointWorldSpace.Set(in firstPoint);
	}

	private void CalculatePointEdgeFriction(in FloatPoint point, CompactEdge edge,
		LedgePointCache edgeCache, LongTermImpactSolver info, ref FloatPoint contactDifference)
	{
		FloatPoint edgeStart = default; CompactLedgeSolver.GetWorldCoordinates(edge, edgeCache, ref edgeStart);
		FloatPoint edgeEnd = default; CompactLedgeSolver.GetWorldCoordinates(edge.GetNext(), edgeCache, ref edgeEnd);

		FloatPoint edgeDirection = default, startToPoint = default;
		edgeDirection.Subtract(in edgeEnd, in edgeStart);
		startToPoint.Subtract(in point, in edgeStart);
		float inverseEdgeLength = FloatMath.InverseSqrt(edgeDirection.SquaredLength());

		FloatPoint perpendicular = default;
		perpendicular.CalculateCrossProduct(in edgeDirection, in startToPoint);
		float distance = perpendicular.Length() * inverseEdgeLength;
		_lastGapLength = distance;

		if (distance * distance > NumericLimits.DoubleEpsilon)
		{
			perpendicular.SetMultiple(in perpendicular, inverseEdgeLength / distance);
		}
		else
		{
			perpendicular.Set(1.0f, 0.0f, 0.0f);
		}
		info.SurfaceNormal.CalculateCrossProductAndNormalize(in edgeDirection, in perpendicular);
		info.ContactPointWorldSpace.Set(in point);

		info.FrictionSpanVectors[0].Set(in perpendicular);

		if (_breakStatus == ContactPointBreakStatus.NeedsRecheck)
		{
			_breakStatus = ContactPointBreakStatus.Normal;
			float inverseSquaredEdgeLength = inverseEdgeLength * inverseEdgeLength;
			float edgeParameter = edgeDirection.DotProduct(in startToPoint) * inverseSquaredEdgeLength;
			if (edgeParameter < 0.0f || edgeParameter > 1.0f)
			{
				info.FrictionIsBroken = true;
			}
		}
	}

	private void CalculateEdgeEdgeFriction(CompactEdge firstEdge, CompactEdge secondEdge,
		LedgePointCache firstEdgeCache,
		LedgePointCache secondEdgeCache, LongTermImpactSolver info, ref FloatPoint contactDifference)
	{
		float secondEdgeParameter, firstEdgeParameter;

		FloatPoint commonNormal = default, firstEdgeDirection = default, secondEdgeDirection = default;
		FloatPoint firstEdgeStart = default; CompactLedgeSolver.GetWorldCoordinates(firstEdge, firstEdgeCache, ref firstEdgeStart);
		FloatPoint firstEdgeEnd = default; CompactLedgeSolver.GetWorldCoordinates(firstEdge.GetNext(), firstEdgeCache, ref firstEdgeEnd);
		FloatPoint secondEdgeStart = default; CompactLedgeSolver.GetWorldCoordinates(secondEdge, secondEdgeCache, ref secondEdgeStart);
		FloatPoint secondEdgeEnd = default; CompactLedgeSolver.GetWorldCoordinates(secondEdge.GetNext(), secondEdgeCache, ref secondEdgeEnd);

		secondEdgeDirection.Subtract(in secondEdgeEnd, in secondEdgeStart);
		secondEdgeDirection.Normalize();
		firstEdgeDirection.Subtract(in firstEdgeEnd, in firstEdgeStart);
		firstEdgeDirection.Normalize();

		commonNormal.CalculateCrossProduct(in firstEdgeDirection, in secondEdgeDirection);

		float squaredNormalLength = commonNormal.SquaredLength();

		if (squaredNormalLength > (NumericLimits.DoubleResolution * NumericLimits.DoubleResolution))
		{
			FloatPoint firstEdgePlaneNormal = default;
			FloatPoint secondEdgePlaneNormal = default;
			firstEdgePlaneNormal.CalculateCrossProduct(in firstEdgeDirection, in commonNormal);
			secondEdgePlaneNormal.CalculateCrossProduct(in secondEdgeDirection, in commonNormal);

			float startOffset, endOffset, planeOffset;
			startOffset = firstEdgePlaneNormal.DotProduct(in secondEdgeStart);
			endOffset = firstEdgePlaneNormal.DotProduct(in secondEdgeEnd);
			float inverseOffsetDifference = 1.0f / (startOffset - endOffset);
			planeOffset = firstEdgePlaneNormal.DotProduct(in firstEdgeStart);
			secondEdgeParameter = (startOffset - planeOffset) * inverseOffsetDifference;

			startOffset = secondEdgePlaneNormal.DotProduct(in firstEdgeStart);
			endOffset = secondEdgePlaneNormal.DotProduct(in firstEdgeEnd);
			inverseOffsetDifference = 1.0f / (startOffset - endOffset);
			planeOffset = secondEdgePlaneNormal.DotProduct(in secondEdgeStart);
			firstEdgeParameter = (startOffset - planeOffset) * inverseOffsetDifference;

			FloatPoint firstEdgeVector = default, secondEdgeVector = default;
			firstEdgeVector.Subtract(in firstEdgeEnd, in firstEdgeStart);
			secondEdgeVector.Subtract(in secondEdgeEnd, in secondEdgeStart);

			FloatPoint firstClosestPoint = default, secondClosestPoint = default;
			firstClosestPoint.SetInterpolate(in firstEdgeStart, in firstEdgeEnd, firstEdgeParameter);
			secondClosestPoint.SetInterpolate(in secondEdgeStart, in secondEdgeEnd, secondEdgeParameter);

			FloatPoint closestPointsConnection = default;
			closestPointsConnection.Subtract(in secondClosestPoint, in firstClosestPoint);

			float length = closestPointsConnection.Length();

			if (length > NumericLimits.DoubleEpsilon)
			{
				_lastGapLength = length;
				info.SurfaceNormal.SetMultiple(in closestPointsConnection, 1.0f / length);
			}
			else
			{
				_lastGapLength = 0.0f;
				info.SurfaceNormal.SetMultiple(in commonNormal, 1.0f / MathF.Sqrt(squaredNormalLength));
			}

			info.FrictionSpanVectors[0].Set(in firstEdgeDirection);
			info.ContactPointWorldSpace.Set(in firstClosestPoint);

			if (_breakStatus == ContactPointBreakStatus.NeedsRecheck)
			{
				_breakStatus = ContactPointBreakStatus.Normal;
				if (secondEdgeParameter < 0.0f || secondEdgeParameter > 1.0f || firstEdgeParameter < 0.0f || firstEdgeParameter > 1.0f)
				{
					info.FrictionIsBroken = true;
				}
			}
		}
		else
		{
			info.FrictionIsBroken = true;
			contactDifference.SetToZero();
			_lastGapLength = MinDistanceSettings.Instance.KeeperDistance;
			info.ContactPointWorldSpace.Set(in firstEdgeStart);
			info.SurfaceNormal.Set(1.0f, 0.0f, 0.0f);
			info.FrictionSpanVectors[0].Set(0.0f, 1.0f, 0.0f);
			firstEdgeParameter = 0.0f;
			secondEdgeParameter = 0.0f;
		}
	}

	public void RecalculateFrictionValues()
	{
		LongTermImpactSolver info = new LongTermImpactSolver();
		info.InitializeTemporaryContactInfo();
		_contactInfo = info;

		FrictionSynapse firstSynapse = this.GetSynapse(0);
		FrictionSynapse secondSynapse = this.GetSynapse(1);

		SynapsePolygonStatus firstStatus = firstSynapse.GetStatus();
		SynapsePolygonStatus secondStatus = secondSynapse.GetStatus();

		{
			FloatPoint contactDifference = default; contactDifference.SetToZero();
			CompactEdge secondEdge = secondSynapse.Edge;
			LedgePointCache secondCache = new LedgePointCache(secondSynapse.OwnerObject, secondEdge.GetCompactLedge());

			CompactEdge firstEdge = firstSynapse.Edge;
			LedgePointCache firstCache = new LedgePointCache(firstSynapse.OwnerObject, firstEdge.GetCompactLedge());

			FloatPoint firstPointWorldSpace = default;

			switch (firstStatus)
			{
				case SynapsePolygonStatus.Ball:
				{
					firstPointWorldSpace.Set(in firstCache.GetObjectCache().WorldFromObject.GetPosition());
					_breakStatus = ContactPointBreakStatus.NeedsRecheck;
					break;
				}

				case SynapsePolygonStatus.Point:
				{
					CompactLedgeSolver.GetWorldCoordinates(firstEdge, firstCache, ref firstPointWorldSpace);
					break;
				}
				case SynapsePolygonStatus.Edge:
				{
					CalculateEdgeEdgeFriction(firstEdge, secondEdge, firstCache, secondCache, info, ref contactDifference);
					break;
				}
				default:
					throw PhysicsLog.FatalError();
			}
			if (firstStatus != SynapsePolygonStatus.Edge)
			{
				switch (secondStatus)
				{
					case SynapsePolygonStatus.Ball:
					{
						ref readonly FloatPoint secondPointWorldSpace = ref secondCache.GetObjectCache().WorldFromObject.GetPosition();
						CalculatePointPointFriction(in firstPointWorldSpace, in secondPointWorldSpace, info, ref contactDifference);
						break;
					}

					case SynapsePolygonStatus.Point:
					{
						FloatPoint secondPointWorldSpace = default; CompactLedgeSolver.GetWorldCoordinates(secondEdge, secondCache, ref secondPointWorldSpace);
						CalculatePointPointFriction(in firstPointWorldSpace, in secondPointWorldSpace, info, ref contactDifference);
						break;
					}
					case SynapsePolygonStatus.Edge:
					{
						CalculatePointEdgeFriction(in firstPointWorldSpace, secondEdge, secondCache, info, ref contactDifference);
						break;
					}
					case SynapsePolygonStatus.Triangle:
					{
						CalculatePointFaceFriction(in firstPointWorldSpace, secondEdge, secondCache, info, ref contactDifference);
						break;
					}
					default:
						throw PhysicsLog.FatalError();
				}
			}

			{
				float firstRadius = firstSynapse.OwnerObject.GetExtraRadius();
				info.ContactPointWorldSpace.AddMultiple(in info.SurfaceNormal, firstRadius);
				_lastGapLength -= firstRadius + secondSynapse.OwnerObject.GetExtraRadius();
			}

			if (_lastGapLength < 0.0f)
			{
				_lastGapLength = 0.0f;
			}
			firstCache.RemoveReference();
			secondCache.RemoveReference();
		}
		info.FrictionSpanVectors[0].Normalize();
		info.FrictionSpanVectors[1].CalculateCrossProduct(in info.SurfaceNormal, in info.FrictionSpanVectors[0]);

		FloatPoint deltaVelocityWorldSpace = default;
		{
			Core? firstCore = firstSynapse.GetObject().GetCore();

			if (!firstCore.PhysicallyUnmovable)
			{
				FloatPoint surfaceNormalCoreSpace = default;

				ref readonly TransformMatrix worldFromCore = ref firstCore.GetWorldFromCorePsi();
				worldFromCore.InverseTransformPoint(in info.ContactPointWorldSpace, ref info.ContactPointCoreSpace[0]);
				worldFromCore.InverseTransformVector(in info.SurfaceNormal, ref surfaceNormalCoreSpace);

				info.ContactCrossNormalCoreSpace[0].CalculateCrossProduct(in info.ContactPointCoreSpace[0], in surfaceNormalCoreSpace);
				firstCore.GetSurfaceSpeedOnTest(in info.ContactPointCoreSpace[0], in firstCore.Speed, in firstCore.RotationSpeed, ref deltaVelocityWorldSpace);

				FloatPoint rotationResponse = default; rotationResponse.SetPairwiseProduct(in info.ContactCrossNormalCoreSpace[0], in firstCore.GetInverseRotationInertia());
				info.InverseVirtualMass = info.ContactCrossNormalCoreSpace[0].DotProduct(in rotationResponse) + firstCore.GetInverseMass();
			}
			else
			{
				firstCore = null;
				deltaVelocityWorldSpace.SetToZero();
				info.InverseVirtualMass = 0.0f;
				info.ContactPointCoreSpace[0].SetToZero();
				info.ContactCrossNormalCoreSpace[0].SetToZero();
			}
			info.ContactCores[0] = firstCore;
		}
		{
			Core? secondCore = secondSynapse.GetObject().GetCore();
			if (!secondCore.PhysicallyUnmovable)
			{
				FloatPoint surfaceNormalCoreSpace = default;

				ref readonly TransformMatrix worldFromCore = ref secondCore.GetWorldFromCorePsi();
				worldFromCore.InverseTransformPoint(in info.ContactPointWorldSpace, ref info.ContactPointCoreSpace[1]);
				worldFromCore.InverseTransformVector(in info.SurfaceNormal, ref surfaceNormalCoreSpace);

				info.ContactCrossNormalCoreSpace[1].CalculateCrossProduct(in info.ContactPointCoreSpace[1], in surfaceNormalCoreSpace);

				FloatPoint secondSurfaceSpeedWorldSpace = default;
				secondCore.GetSurfaceSpeedOnTest(in info.ContactPointCoreSpace[1], in secondCore.Speed, in secondCore.RotationSpeed, ref secondSurfaceSpeedWorldSpace);
				deltaVelocityWorldSpace.Subtract(in secondSurfaceSpeedWorldSpace);

				FloatPoint rotationResponse = default; rotationResponse.SetPairwiseProduct(in info.ContactCrossNormalCoreSpace[1], in secondCore.GetInverseRotationInertia());
				info.InverseVirtualMass += info.ContactCrossNormalCoreSpace[1].DotProduct(in rotationResponse) + secondCore.GetInverseMass();
			}
			else
			{
				info.ContactPointCoreSpace[1].SetToZero();
				info.ContactCrossNormalCoreSpace[1].SetToZero();
				secondCore = null;
			}
			info.ContactCores[1] = secondCore;
		}
		info.VirtualMass = 1.0f / info.InverseVirtualMass;
		{
			PhysicsTime currentTime = firstSynapse.GetObject().Environment.GetCurrentTime();
			float deltaTime = currentTime - _lastFrictionValuesRecalculationTime;
			_lastFrictionValuesRecalculationTime = currentTime;

			this._frictionSpanCoordinates[0] -= deltaVelocityWorldSpace.DotProduct(in info.FrictionSpanVectors[0]) * deltaTime;
			_frictionSpanCoordinates[1] -= deltaVelocityWorldSpace.DotProduct(in info.FrictionSpanVectors[1]) * deltaTime;
		}
	}

	public ContactPoint(MinDistance minDistance)
	{
		RealSynapse firstSynapse = minDistance.GetSortedSynapse(0);
		_synapses[0] = new FrictionSynapse(this, firstSynapse.GetObject(), firstSynapse.Edge, firstSynapse.GetStatus());
		RealSynapse secondSynapse = minDistance.GetSortedSynapse(1);
		_synapses[1] = new FrictionSynapse(this, secondSynapse.GetObject(), secondSynapse.Edge, secondSynapse.GetStatus());

		PhysicsEnvironment environment = minDistance.GetEnvironment();
		_lastFrictionValuesRecalculationTime = environment.GetCurrentTime();

		if (secondSynapse.GetStatus() == SynapsePolygonStatus.Triangle)
		{
			CompactEdge triangleEdge = secondSynapse.Edge;
			FloatPoint triangleHesseInFaceSpace = default;
			CompactLedgeSolver.CalculateObjectHesseNotNormalized(triangleEdge, triangleEdge.GetCompactLedge(), ref triangleHesseInFaceSpace);
			_inverseTriangleDeterminant = 1.0f / triangleHesseInFaceSpace.Length();
		}

		_oldDynamicFrictionEnergy = 0.0f;
		_nowFrictionPressure = 0.0f;
		_breakStatus = ContactPointBreakStatus.NeedsRecheck;

		this._frictionSpanCoordinates[0] = 0.0f;
		_frictionSpanCoordinates[1] = 0.0f;

		_lastGapLength = MinDistanceSettings.Instance.FrictionDistance;
		_hasNegativePullSince = 0;
	}

	internal void StaticFrictionSingle(SimulationEvent simulationEvent, float desiredGap, float speedupFactor)
	{
		LongTermImpactSolver info = GetContactInfo();
		float closingSpeed = info.GetClosingSpeed();
		float gapDifference = desiredGap - this.GetGapLength();
		float desiredGapSpeed = FrictionSolver.CalculateDesiredGapSpeed(closingSpeed, gapDifference, speedupFactor);
		float virtualMass = info.VirtualMass;
		float impulse = desiredGapSpeed * virtualMass;

		if (impulse > 0.0f)
		{
			_nowFrictionPressure = impulse * simulationEvent.InverseDeltaTime;
			FrictionSolver.ApplyImpulse(info, impulse);
		}
		else
		{
			_nowFrictionPressure = 0.0f;
		}
	}

	internal float ApplyFrictionLocalConstraint2d(SimulationEvent simulationEvent)
	{
		LongTermImpactSolver info = GetContactInfo();
		float maximumImpulseForce = _realFrictionFactor * _nowFrictionPressure * simulationEvent.DeltaTime;
		if (maximumImpulseForce < NumericLimits.FloatResolution)
			return 0.0f;

		CoreReactionSolver reactionSolver = new CoreReactionSolver();
		FloatPoint impulses = default;
		float squaredImpulse;
		Core? firstCore = info.ContactCores[0];
		Core? secondCore = info.ContactCores[1];

		reactionSolver.InitializeTranslationWorldSpace(firstCore, secondCore, in info.ContactPointWorldSpace, in info.FrictionSpanVectors[0], in info.FrictionSpanVectors[1]);

		float desiredVelocityX = _frictionSpanCoordinates[0] * simulationEvent.InverseDeltaTime - reactionSolver.DeltaVelocityDirectionSpace.Coordinates[0];
		float desiredVelocityY = _frictionSpanCoordinates[1] * simulationEvent.InverseDeltaTime - reactionSolver.DeltaVelocityDirectionSpace.Coordinates[1];

		ref TransformMatrix velocityFromImpulse = ref reactionSolver.VelocityFromImpulseDirectionSpace;

		float inverseXX = 0, inverseXY = 0, inverseYX = 0, inverseYY = 0;

		float responseXX = velocityFromImpulse.GetElement(0, 0);
		float responseXY = velocityFromImpulse.GetElement(0, 1);
		float responseYY = velocityFromImpulse.GetElement(1, 1);

		ResultCode invertResult = FloatMath.Invert2x2Matrix(responseXX, responseXY, responseXY, responseYY, ref inverseXX, ref inverseXY, ref inverseYX, ref inverseYY);
		if (invertResult != ResultCode.Success)
			return 0.0f;

		impulses.Coordinates[0] = inverseXX * desiredVelocityX + inverseXY * desiredVelocityY;
		impulses.Coordinates[1] = inverseYX * desiredVelocityX + inverseYY * desiredVelocityY;

		squaredImpulse = impulses.Coordinates[0] * impulses.Coordinates[0] + impulses.Coordinates[1] * impulses.Coordinates[1];

		if (squaredImpulse > maximumImpulseForce * maximumImpulseForce)
		{
			float inverseImpulseLength = FloatMath.InverseSqrt(squaredImpulse);
			float clipFactor = maximumImpulseForce * inverseImpulseLength;
			impulses.Coordinates[0] *= clipFactor;
			impulses.Coordinates[1] *= clipFactor;
		}

		reactionSolver.ExertTwoDimensionalImpulse(firstCore, secondCore, ref impulses);

		float energy = squaredImpulse * simulationEvent.DeltaTime * simulationEvent.DeltaTime;
		energy *= (_frictionSpanCoordinates[0] * _frictionSpanCoordinates[0] + _frictionSpanCoordinates[1] * _frictionSpanCoordinates[1]);
		energy = 0.5f * MathF.Sqrt(energy);
		float energyDifference = energy - _oldDynamicFrictionEnergy;
		_oldDynamicFrictionEnergy = energy;
		return energyDifference;
	}

	internal float GetPossibleFrictionSlideWay()
	{
		float wayPassedThroughPressure;
		wayPassedThroughPressure = _nowFrictionPressure * _realFrictionFactor * _inverseWorstCaseVirtualMass;
		return wayPassedThroughPressure;
	}

	internal void ClipPretension(float maxLength)
	{
		float squaredSpringLength = _frictionSpanCoordinates[0] * _frictionSpanCoordinates[0] + _frictionSpanCoordinates[1] * _frictionSpanCoordinates[1];
		if (squaredSpringLength > maxLength * maxLength + NumericLimits.FloatResolution)
		{
			float inverseSpringLength = FloatMath.InverseSqrt(squaredSpringLength);
			float shrinkFactor = maxLength * inverseSpringLength;
			_frictionSpanCoordinates[0] *= shrinkFactor;
			_frictionSpanCoordinates[1] *= shrinkFactor;
			_breakStatus = ContactPointBreakStatus.NeedsRecheck;
		}
	}

	internal void EaseTheFrictionForce(ref FloatPoint easeDifference)
	{
		LongTermImpactSolver info = GetContactInfo();
		_frictionSpanCoordinates[0] += easeDifference.DotProduct(in info.FrictionSpanVectors[0]);
		_frictionSpanCoordinates[1] += easeDifference.DotProduct(in info.FrictionSpanVectors[1]);
		return;
	}

	protected virtual void Destruct()
	{
		FrictionSynapse firstSynapse = GetSynapse(0);
		firstSynapse.GetObject().GetSurfaceManager().RemoveReferenceToLedge();
		FrictionSynapse secondSynapse = GetSynapse(1);
		secondSynapse.GetObject().GetSurfaceManager().RemoveReferenceToLedge();
		GetSynapse(0).RemoveFromObject();
		GetSynapse(1).RemoveFromObject();
	}

	internal void Delete() => Destruct();

	internal void CalculateWorstCaseVirtualMass()
	{
		Core[] cores = new Core[2];
		for (int sideIndex = 0; sideIndex < 2; sideIndex++)
		{
			cores[sideIndex] = GetSynapse(sideIndex).GetObject().GetCore();
		}
		float worstCaseVirtualMass;
		if (cores[0].PhysicallyUnmovable)
		{
			worstCaseVirtualMass = cores[1].CalculateWorstCaseVirtualMass(in GetContactInfo().ContactPointCoreSpace[1]);
		}
		else
		{
			if (cores[1].PhysicallyUnmovable)
			{
				worstCaseVirtualMass = cores[0].CalculateWorstCaseVirtualMass(in GetContactInfo().ContactPointCoreSpace[0]);
			}
			else
			{
				FixedArray2<float> coreVirtualMasses = default;
				for (int sideIndex = 0; sideIndex < 2; sideIndex++)
				{
					coreVirtualMasses[sideIndex] = cores[sideIndex].CalculateWorstCaseVirtualMass(in GetContactInfo().ContactPointCoreSpace[sideIndex]);
				}
				worstCaseVirtualMass = (coreVirtualMasses[0] * coreVirtualMasses[1]) / (coreVirtualMasses[0] + coreVirtualMasses[1]);
			}
		}
		_inverseWorstCaseVirtualMass = 1.0f / worstCaseVirtualMass;
	}

	internal bool IsSameAs(MinDistance minDistance)
	{
		FrictionSynapse ownFirstSynapse = this.GetSynapse(0);
		FrictionSynapse ownSecondSynapse = this.GetSynapse(1);
		RealSynapse otherFirstSynapse = minDistance.GetSynapse(0);
		RealSynapse otherSecondSynapse = minDistance.GetSynapse(1);

		if (ownFirstSynapse.OwnerObject == otherFirstSynapse.LinkedObject && ownSecondSynapse.OwnerObject == otherSecondSynapse.LinkedObject)
		{
			if (ownFirstSynapse.IsSameAs(otherFirstSynapse) && ownSecondSynapse.IsSameAs(otherSecondSynapse))
			{
				return true;
			}
		}
		if (ownSecondSynapse.OwnerObject == otherFirstSynapse.LinkedObject && ownFirstSynapse.OwnerObject == otherSecondSynapse.LinkedObject)
		{
			if (ownSecondSynapse.IsSameAs(otherFirstSynapse) && ownFirstSynapse.IsSameAs(otherSecondSynapse))
			{
				return true;
			}
		}
		return false;
	}

	public const float MaxRotationUncertainty = 0.5f;
	public const float CollisionDetectionMinInverseTime = 200.0f;

	public void GetMaterialInfo(Span<Material> materials)
	{
		int synapseIndex;
		for (synapseIndex = 0; synapseIndex < 2; synapseIndex++)
		{
			int materialIndex = this.GetSynapse(synapseIndex).GetMaterialIndex();
			if (materialIndex == 0)
			{
				materials[synapseIndex] = GetSynapse(synapseIndex).GetObject().DefaultMaterial;
			}
			else
			{
				PhysicsEnvironment environment = GetSynapse(0).GetObject().GetEnvironment();
				materials[synapseIndex] = environment.GetMaterialManager().GetIndexedMaterial();
			}
		}
	}

	internal void ReadMaterialsForContactSituation(LongTermImpactSolver info)
	{
		RealObject firstObject, secondObject;
		firstObject = GetSynapse(0).GetObject();
		secondObject = GetSynapse(1).GetObject();

		GetMaterialInfo(info.Materials);

		PhysicsEnvironment environment = firstObject.GetEnvironment();

		info.Objects[0] = firstObject;
		info.Objects[1] = secondObject;

		info.CompactEdges[0] = GetSynapse(0).Edge;
		info.CompactEdges[1] = GetSynapse(1).Edge;

		MaterialManager materialManager = environment.GetMaterialManager();

		info.Impact.PercentEnergyConservation = materialManager.GetElasticity(info);

		_realFrictionFactor = materialManager.GetFrictionFactor(info);
	}

	private float GetRotationSpeedUncertainty()
	{
		float rotationUncertainty = 0.0f;
		int synapseIndex;
		for (synapseIndex = 0; synapseIndex < 2; synapseIndex++)
		{
			Core? core = GetContactInfo().ContactCores[synapseIndex];
			if (core != null)
			{
				FrictionSynapse synapse = this.GetSynapse(synapseIndex);
				if (synapse.GetStatus() != SynapsePolygonStatus.Ball)
				{
					float squaredTangent = core.RotationSpeed.SquaredLength() * 1.0f / CollisionDetectionMinInverseTime * 1.0f / CollisionDetectionMinInverseTime;

					float maxSquaredTangent = MaxRotationUncertainty * MaxRotationUncertainty;
					if (squaredTangent > maxSquaredTangent)
					{
						squaredTangent = maxSquaredTangent;
					}
					float angle = MathF.Sqrt(squaredTangent);
					float uncertainDistance = (1.0f - MathF.Cos(angle)) * core.UpperLimitRadius;

					float uncertainSpeed = uncertainDistance * core.Environment.GetInverseDeltaPsiTime();

					rotationUncertainty = rotationUncertainty + uncertainSpeed;
				}
			}
		}
		return rotationUncertainty;
	}

	internal float GetRescueSpeedImpact(PhysicsEnvironment environment)
	{
		float rescueSpeed = 0.0f;
		float gapLength = GetGapLength();
		if (gapLength < MinDistanceSettings.Instance.MinCollisionDistance)
		{
			rescueSpeed = (MinDistanceSettings.Instance.MinCollisionDistance - gapLength) * environment.GetInverseDeltaPsiTime();
		}
		else
		{
			GetContactInfo().Impact.RescueSpeedAddon = 0.0f;
		}
		float rotationUncertainty = this.GetRotationSpeedUncertainty();
		rescueSpeed += rotationUncertainty;

		return 2.0f * rescueSpeed;
	}

	internal void CalculateCollisionDistance()
	{
		LongTermImpactSolver info = GetContactInfo();

		info.CollisionTimeIsValid = true;

		if (GetGapLength() > MinDistanceSettings.Instance.MaxDistanceForImpactSystem)
		{
			info.Impact.DistanceReachedInTime = 1E20f;
			return;
		}
		PhysicsEnvironment environment = GetSynapse(0).GetObject().GetEnvironment();

		info.Impact.RescueSpeedAddon = this.GetRescueSpeedImpact(environment);
		float closingSpeed = info.GetClosingSpeed();
		info.Impact.DistanceReachedInTime = GetGapLength() - (closingSpeed + info.Impact.RescueSpeedAddon * 0.5f) * environment.GetDeltaPsiTime();
	}
}
