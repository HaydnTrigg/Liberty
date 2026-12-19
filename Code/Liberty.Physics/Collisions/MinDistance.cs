using System.Diagnostics;
using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class MinDistance : MinDistanceBase
{
	protected internal int RecalculationTimeCode;

	public MinDistance? Next;
	public MinDistance? Previous;

	public RealSynapse GetSynapse(int synapseIndex) => (RealSynapse)Synapses[synapseIndex];
	public RealSynapse GetSortedSynapse(int sortedIndex) => (RealSynapse)Synapses[SynapsesSwapped ? 1 - sortedIndex : sortedIndex];
	public float CollisionDistance => MinDistanceSettings.Instance.CollisionDistances[CollisionDistanceSelector];

	public virtual bool IsRecursive() => false;

	public PhysicsEnvironment Environment => GetSynapse(0).LinkedObject.Environment;

	private static bool IsCollisionEvent(CollisionType eventType) => eventType is CollisionType.None or CollisionType.PointPointCollision or
		CollisionType.PointFaceCollision or CollisionType.PointEdgeCollision or CollisionType.EdgeEdgeCollision;

	protected internal virtual void MinDistanceRescuePush()
	{
		RealObject firstObject = GetSynapse(0).LinkedObject;
		RealObject secondObject = GetSynapse(1).LinkedObject;

		firstObject.Environment.AnomalyManager.InterPenetration(this, firstObject, secondObject);
	}

	public MinDistanceRecalculationType RecalculateInvalidMinDistance()
	{
		int timeCode = this.Environment.CurrentTimeCode;
		if (RecalculationTimeCode == timeCode)
		{
			return MinDistanceRecalculationType.AlreadyCalculated;
		}
		RecalculationTimeCode = timeCode;

		MinDistanceMinimizer minimizer = new MinDistanceMinimizer(this);
		minimizer.StepsBeforeLoopCheck = 0;

		MinDistanceRecalculationType result = minimizer.Minimize();
		if (result == MinDistanceRecalculationType.Success)
		{
			RecalculationResult = MinDistanceRecalculationResult.Success;
			return result;
		}
		RecalculationResult = MinDistanceRecalculationResult.Intrusion;

		if (result == MinDistanceRecalculationType.Backside)
		{
			minimizer.PierceMinDistance();
		}
		else if (result != MinDistanceRecalculationType.EndlessLoop)
		{
			throw new UnreachableException();
		}

		if (this.Function == MinDistanceFunction.Phantom ||
			this.Status == MinDistanceStatus.HullRecursive)
		{
			return result;
		}
		MinDistanceRescuePush();
		return result;
	}

	public MinDistanceRecalculationType RecalculateMinDistance()
	{
		int timeCode = this.Environment.CurrentTimeCode;
		if (RecalculationTimeCode == timeCode)
		{
			return MinDistanceRecalculationType.AlreadyCalculated;
		}

		RecalculationTimeCode = timeCode;

		MinDistanceMinimizer minimizer = new MinDistanceMinimizer(this);
		int pierceCounter = 0;
		while (true)
		{
			MinDistanceRecalculationType result = minimizer.Minimize();
			if (result == MinDistanceRecalculationType.Success)
			{
				RecalculationResult = MinDistanceRecalculationResult.Success;
				return result;
			}
			RecalculationResult = MinDistanceRecalculationResult.Intrusion;

			if (result == MinDistanceRecalculationType.Backside)
			{
				minimizer.PierceMinDistance();
				if (++pierceCounter < MinDistanceSettings.MaxPiercings)
				{
					continue;
				}
			}
			else if (result != MinDistanceRecalculationType.EndlessLoop)
			{
				throw new UnreachableException();
			}

			if (this.Function == MinDistanceFunction.Phantom ||
				this.Status == MinDistanceStatus.HullRecursive)
			{
				return result;
			}
			MinDistanceRescuePush();
			return result;
		}
	}

	internal static Collision? s_currentImpactMinDistance = null;
	internal static Collision? s_deleteAfterImpact = null;
	internal static int s_updateExactMinDistanceEventsCount = 0;
	internal static bool HoldsImpactMinDistance(Collision collision)
	{
		for (Collision? holder = s_currentImpactMinDistance; holder != null; holder = holder.Delegator as Collision)
		{
			if (holder == collision)
			{
				return true;
			}
		}
		return false;
	}

	public MinDistance(PhysicsEnvironment environment, ICollisionDelegator delegator) : base(delegator)
	{
		SerialNumber = environment.NextSerialNumber();
		RecalculationTimeCode = 0;
	}

	public override void Delete()
	{
		PhysicsEnvironment environment = GetMinDistanceSynapse(0).LinkedObject.Environment;

		MinDistanceManager manager = environment.MinDistanceManager;
		MinDistance minDistance = (MinDistance)this;
		if (IsInPhantomSet)
		{
			MinDistanceManager.MinDistanceLeftPhantom(minDistance);
		}

		switch (Status)
		{
			case MinDistanceStatus.Exact:
				manager.RemoveExactMinDistance(minDistance);
				break;
			case MinDistanceStatus.Hull:
			case MinDistanceStatus.HullRecursive:
				manager.RemoveHullMinDistance(minDistance);
				break;
			case MinDistanceStatus.Invalid:
				manager.RemoveInvalidMinDistance(minDistance);
				break;

			case MinDistanceStatus.Uninitialized:
				break;
		}

		minDistance.GetSynapse(0).LinkedObject.SurfaceManager.RemoveReferenceToLedge();
		minDistance.GetSynapse(1).LinkedObject.SurfaceManager.RemoveReferenceToLedge();

		Delegator.CollisionIsGoingToBeDeletedEvent(this);

		base.Delete();
	}

	public void InitializeMinDistance(RealObject firstObject, RealObject secondObject, CompactEdge firstEdge, CompactEdge secondEdge)
	{
		RealSynapse firstSynapse = this.GetSynapse(0);
		RealSynapse secondSynapse = this.GetSynapse(1);

		switch (secondObject.Type)
		{
			case ObjectType.Polygon:
				secondSynapse.InitializeSynapse(secondObject, secondEdge, SynapsePolygonStatus.Point);
				secondObject.SurfaceManager.AddReferenceToLedge();
				break;
			case ObjectType.Ball:
				if (firstObject.Type == ObjectType.Ball)
				{
					if (firstObject.SerialNumber < secondObject.SerialNumber)
					{
						RealSynapse swapSynapse; swapSynapse = firstSynapse; firstSynapse = secondSynapse; secondSynapse = swapSynapse;
					}
				}
				else
				{
					RealSynapse swapSynapse; swapSynapse = firstSynapse; firstSynapse = secondSynapse; secondSynapse = swapSynapse;
				}
				secondSynapse.InitializeSynapse(secondObject, secondEdge, SynapsePolygonStatus.Ball);
				break;
			default:
				throw new UnreachableException();
		}
		switch (firstObject.Type)
		{
			case ObjectType.Polygon:
				firstSynapse.InitializeSynapse(firstObject, firstEdge, SynapsePolygonStatus.Point);
				firstObject.SurfaceManager.AddReferenceToLedge();
				break;
			case ObjectType.Ball:
				firstSynapse.InitializeSynapse(firstObject, firstEdge, SynapsePolygonStatus.Ball);
				break;
			default:
				throw new UnreachableException();
		}

		this.SumExtraRadius = firstObject.ExtraRadius + secondObject.ExtraRadius;

		MinDistanceManager manager = firstObject.Environment.MinDistanceManager;

		if (firstObject.ControllerPhantom != null || secondObject.ControllerPhantom != null)
		{
			this.Function = MinDistanceFunction.Phantom;
			manager.InsertAndRecalculatePhantomMinDistance(this);
		}
		else
		{
			manager.InsertAndRecalculateExactMinDistance(this);
		}
	}

	public virtual void ExactMinDistanceWentInvalid(MinDistanceManager manager)
	{
		manager.RemoveExactMinDistance(this);
		manager.InsertInvalidMinDistance(this);
	}

	public void UpdateExactMinDistanceEvents(bool allowHullConversion, MinDistanceEventHint eventHint)
	{
		RealSynapse firstSynapse = GetSortedSynapse(0);
		RealSynapse secondSynapse = GetSortedSynapse(1);
		Core firstCore = firstSynapse.LinkedObject.PhysicalCore;
		Core secondCore = secondSynapse.LinkedObject.PhysicalCore;
		PhysicsEnvironment environment = Environment;

		MinDistanceEventSolver eventSolver = new MinDistanceEventSolver { TargetMinDistance = this };
		eventSolver.SumMaxSurfaceRotationSpeed = firstCore.MaxSurfaceRotationSpeed + secondCore.MaxSurfaceRotationSpeed;
		eventSolver.WorstCaseSpeed = eventSolver.SumMaxSurfaceRotationSpeed + firstCore.CurrentSpeed + secondCore.CurrentSpeed + 2.0f * NumericLimits.FloatEpsilon;

		if (this.MinListIndex != MinList.Unused)
		{
			TimeManager timeManager = environment.TimeManager;
			timeManager.RemoveEvent(this);
			this.MinListIndex = MinList.Unused;
		}

		float collisionDistance = this.CollisionDistance;
		float hullCheckLength = collisionDistance + environment.DeltaPsiTime * eventSolver.WorstCaseSpeed * 2.1f;
		MinDistanceManager manager = environment.MinDistanceManager;

		if (Length > hullCheckLength)
		{
			if (allowHullConversion)
			{
				manager.RemoveExactMinDistance(this);
				MinDistanceManager.InsertHullMinDistance(this, Length - collisionDistance);
			}
			return;
		}

		eventSolver.ProjectedCenterSpeed = secondCore.Speed.DotProduct(in ContactPlane) - firstCore.Speed.DotProduct(in ContactPlane);

		float firstProjectedRotationSpeed = ContactPlane.DotProduct(in firstCore.RotationAxisWorldSpace);
		firstProjectedRotationSpeed *= firstProjectedRotationSpeed;
		firstProjectedRotationSpeed = MathF.Sqrt(1.001f - firstProjectedRotationSpeed) * firstCore.MaxSurfaceRotationSpeed;

		float secondProjectedRotationSpeed = ContactPlane.DotProduct(in secondCore.RotationAxisWorldSpace);
		secondProjectedRotationSpeed *= secondProjectedRotationSpeed;
		secondProjectedRotationSpeed = MathF.Sqrt(1.001f - secondProjectedRotationSpeed) * secondCore.MaxSurfaceRotationSpeed;
		eventSolver.MaxCollisionSpeed = firstProjectedRotationSpeed + secondProjectedRotationSpeed + eventSolver.ProjectedCenterSpeed;
		eventSolver.CurrentTime = environment.CurrentTime;
		eventSolver.MaxTime = environment.TimeOfNextPsi;

		float length = Length;

		if (eventSolver.MaxCollisionSpeed < MinDistanceSettings.Instance.SpeedAfterKeeperDistance)
		{
			if (eventSolver.MaxCollisionSpeed < NumericLimits.DoubleEpsilon)
			{
				return;
			}
		}

		float timeToNextPsi = eventSolver.MaxTime - eventSolver.CurrentTime;
		float maxApproach = timeToNextPsi * eventSolver.MaxCollisionSpeed;
		float safetyDistance = this.CollisionDistance + maxApproach;

		if (length >= safetyDistance)
		{
			return;
		}

		if (this.Function == MinDistanceFunction.Phantom)
		{
			return;
		}

		if (CollisionDistanceSelector > 0)
		{
			if (s_updateExactMinDistanceEventsCount++ > 2)
			{
				CollisionDistanceSelector -= 1;
				s_updateExactMinDistanceEventsCount = 0;
			}
		}
		eventSolver.CalculateTimeOfNextEvent();

		ref PhysicsTime nextEventTime = ref eventSolver.EventTimeOut;

		if (eventSolver.EventTypeOut != CollisionType.None)
		{
			if (nextEventTime - eventSolver.CurrentTime < NumericLimits.FloatResolution)
			{
				if (eventHint == MinDistanceEventHint.Now)
				{
					nextEventTime = eventSolver.CurrentTime;
				}
				else
				{
					float distanceAboveRealCollision = length - MinDistanceSettings.Instance.RealCollisionDistance;
					if ((eventHint == MinDistanceEventHint.BigDelay) || !IsCollisionEvent(eventSolver.EventTypeOut))
					{
						if (distanceAboveRealCollision >= NumericLimits.DoubleResolution)
						{
							nextEventTime = environment.CurrentTime + distanceAboveRealCollision / eventSolver.WorstCaseSpeed +
								(MinDistanceSettings.Instance.EventQueueMinDeltaTimeBase * 1e-4f) * environment.DeltaPsiTime;
						}
						else
						{
							nextEventTime = environment.CurrentTime + (MinDistanceSettings.Instance.EventQueueMinDeltaTimeBase * 1e-3f)
								* environment.DeltaPsiTime;
						}
					}
					else
					{
						if (distanceAboveRealCollision >= NumericLimits.DoubleResolution)
						{
							nextEventTime = environment.CurrentTime + 0.1f * distanceAboveRealCollision / eventSolver.WorstCaseSpeed
								+ (MinDistanceSettings.Instance.EventQueueMinDeltaTimeBase * 1e-7f) * environment.DeltaPsiTime;
						}
						else
						{
							nextEventTime = environment.CurrentTime + (MinDistanceSettings.Instance.EventQueueMinDeltaTimeBase * 1e-5f)
								* environment.DeltaPsiTime;
						}
					}

					if (nextEventTime - environment.TimeOfNextPsi >= 0.0f)
						return;
				}
			}

			TimeManager eventTimeManager = environment.TimeManager;

			float eventTime = nextEventTime - eventTimeManager.BaseTime;
			this.MinListIndex = (int)eventTimeManager.EventsByTime.Add(this, eventTime);

			this.NextEventType = eventSolver.EventTypeOut;
		}
	}

	protected internal void HullManagerIsReset(float hullTimeShift, float centerHullTimeShift) =>
		SumAngularHullTime += hullTimeShift - centerHullTimeShift;

	protected internal void MinDistanceHullLimitExceededEvent(float hullIntrusionValue)
	{
		if (Status == MinDistanceStatus.HullRecursive)
		{
			RecursiveMinDistance recursiveMinDistance = (RecursiveMinDistance)this;
			recursiveMinDistance.RecursiveHullLimitExceededEvent();
			return;
		}

		RealSynapse firstSynapse = GetSortedSynapse(0);
		RealSynapse secondSynapse = GetSortedSynapse(1);

		RealObject firstObject = firstSynapse.LinkedObject;
		RealObject secondObject = secondSynapse.LinkedObject;
		HullManager firstHullManager = firstObject.HullManager;
		HullManager secondHullManager = secondObject.HullManager;

		Core firstCore = firstObject.PhysicalCore;

		Core secondCore = secondObject.PhysicalCore;

		PhysicsTime currentTime = firstObject.Environment.CurrentTime;
		FloatPoint firstCenter = default; firstCore.CalculatePositionAt(currentTime, ref firstCenter);
		FloatPoint secondCenter = default; secondCore.CalculatePositionAt(currentTime, ref secondCenter);

		FloatPoint centerDifference = firstCenter - secondCenter;

		float firstSpeed = firstCore.CurrentSpeed + firstCore.MaxSurfaceRotationSpeed + NumericLimits.DoubleEpsilon;
		float secondSpeed = secondCore.CurrentSpeed + secondCore.MaxSurfaceRotationSpeed + NumericLimits.DoubleEpsilon;
		float totalSpeed = firstSpeed + secondSpeed;

		if (!DisableHalfspaceOptimization)
		{
			float newContactDotCenterDifference = centerDifference.DotProduct(in ContactPlane);
			float deltaCenterDistance = ContactDotCenterDifference - newContactDotCenterDifference;

			float firstAngularHullTime = firstHullManager.GetAngularHullTime(currentTime);
			float secondAngularHullTime = secondHullManager.GetAngularHullTime(currentTime);

			float sumAngularHullTime = firstAngularHullTime + secondAngularHullTime;
			float angularMovement = sumAngularHullTime - this.SumAngularHullTime;

			float estimatedDistance = this.Length - angularMovement - deltaCenterDistance + hullIntrusionValue;
			const float LookAheadFactor = 6.0f;

			if (estimatedDistance > totalSpeed * firstObject.Environment.DeltaPsiTime * LookAheadFactor)
			{
				this.SumAngularHullTime = sumAngularHullTime;
				this.ContactDotCenterDifference = newContactDotCenterDifference;
				this.Length = estimatedDistance - hullIntrusionValue;

				float distanceFactor = estimatedDistance / totalSpeed;
				float firstHullDistance = distanceFactor * firstSpeed;
				float secondHullDistance = distanceFactor * secondSpeed;

				firstSynapse.LinkedObject.HullManager.UpdateSynapse(firstSynapse, currentTime, firstHullDistance);
				secondSynapse.LinkedObject.HullManager.UpdateSynapse(secondSynapse, currentTime, secondHullDistance);
				return;
			}
		}

		MinDistanceManager manager = firstObject.Environment.MinDistanceManager;
		manager.RemoveHullMinDistance(this);

		if (this.Function != MinDistanceFunction.Phantom)
		{
			manager.InsertAndRecalculateExactMinDistance(this);
		}
		else
		{
			manager.InsertAndRecalculatePhantomMinDistance(this);
		}
	}

	public override void SimulateTimeEvent(PhysicsEnvironment environment)
	{
		MinDistance minDistance = this;

		minDistance.RecalculateMinDistance();

		if (minDistance.RecalculationResult == MinDistanceRecalculationResult.Success)
		{
			if (IsCollisionEvent(minDistance.NextEventType))
			{
				float length = minDistance.Length;
				float impactDistance = this.CollisionDistance + MinDistanceSettings.Instance.MinDistanceChangeForceDistance;
				if (length < impactDistance)
				{
					s_currentImpactMinDistance = minDistance;
					minDistance.DoImpact();
					s_currentImpactMinDistance = null;
					if (s_deleteAfterImpact != null)
					{
						Collision dropped = s_deleteAfterImpact;
						s_deleteAfterImpact = null;
						dropped.Delete();
					}
				}
				else
				{
					minDistance.UpdateExactMinDistanceEvents(false, MinDistanceEventHint.BigDelay);
				}
			}
			else
			{
				minDistance.UpdateExactMinDistanceEvents(false, MinDistanceEventHint.SmallDelay);
			}
		}
	}

	public ContactPoint? TryToGenerateManagedFriction(ref FrictionSystem? associatedFrictionSystem, ref bool hasNewContact, SimulationUnit survivingSimulationUnit, bool recalculateFrictionValues)
	{
		MinDistance minDistance = this;
		RealObject firstObject = GetSortedSynapse(0).LinkedObject;
		RealObject secondObject = GetSortedSynapse(1).LinkedObject;

		FrictionSystem firstFrictionSystem, secondFrictionSystem;
		FrictionInfoForCore? firstFrictionInfo, secondFrictionInfo;

		Core firstCore = firstObject.FrictionCore;
		Core secondCore = secondObject.FrictionCore;

		if (firstCore.PhysicallyUnmovable)
		{
			Core swappedCore;
			swappedCore = firstCore;
			firstCore = secondCore;
			secondCore = swappedCore;
		}

		firstFrictionInfo = firstCore.GetMovableCoreFrictionInfo();

		PhysicsEnvironment environment = firstCore.Environment;
		ContactPoint? contactPoint;
		bool wasGenerated = false;

		contactPoint = FrictionManager.GenerateContactPoint(minDistance, ref wasGenerated);
		if (contactPoint == null)
		{
			hasNewContact = false;
			return null;
		}
		if (!wasGenerated)
		{
			Debug.Assert(firstFrictionInfo != null);
			associatedFrictionSystem = firstFrictionInfo.OwnerSystem;
			hasNewContact = false;
			if (recalculateFrictionValues)
			{
				contactPoint.RecalculateFrictionValues();
				contactPoint.ReadMaterialsForContactSituation(contactPoint.ContactInfo);
			}
			return contactPoint;
		}
		if (recalculateFrictionValues)
		{
			contactPoint.RecalculateFrictionValues();
			contactPoint.ReadMaterialsForContactSituation(contactPoint.ContactInfo);
		}

		hasNewContact = true;

		FrictionSystem affectedFrictionSystem;

		if (firstFrictionInfo != null)
		{
			firstFrictionSystem = firstFrictionInfo.OwnerSystem;
			secondFrictionInfo = secondCore.GetFrictionInfo(firstFrictionSystem);
			if (secondFrictionInfo != null)
			{
				firstFrictionSystem.AddContactToSystem(contactPoint);
				firstFrictionSystem.ContactAddedUpdatePairInfo(contactPoint);
				affectedFrictionSystem = firstFrictionSystem;
			}
			else
			{
				secondFrictionInfo = secondCore.PhysicallyUnmovable ? null : secondCore.GetMovableCoreFrictionInfo();
				if (secondFrictionInfo != null)
				{
					firstFrictionSystem.MergeFrictionSystem(secondFrictionInfo.OwnerSystem);
				}
				else
				{
					secondFrictionInfo = new FrictionInfoForCore { OwnerSystem = firstFrictionSystem };
					secondCore.AddFrictionInfo(secondFrictionInfo);
					firstFrictionSystem.AddCoreToSystem(secondCore);
				}

				firstFrictionSystem.AddContactToSystem(contactPoint);
				firstFrictionSystem.ContactAddedUpdatePairInfo(contactPoint);
				affectedFrictionSystem = firstFrictionSystem;
			}
		}
		else
		{
			secondFrictionInfo = !secondCore.PhysicallyUnmovable ? secondCore.GetMovableCoreFrictionInfo() : null;
			if (secondFrictionInfo != null)
			{
				secondFrictionSystem = secondFrictionInfo.OwnerSystem;
				firstFrictionInfo = new FrictionInfoForCore { OwnerSystem = secondFrictionSystem };
				firstCore.AddFrictionInfo(firstFrictionInfo);
				secondFrictionSystem.AddCoreToSystem(firstCore);
				secondFrictionSystem.AddContactToSystem(contactPoint);
				secondFrictionSystem.ContactAddedUpdatePairInfo(contactPoint);
				affectedFrictionSystem = secondFrictionSystem;
			}
			else
			{
				FrictionSystem newSystem;
				newSystem = new FrictionSystem(environment);
				secondFrictionInfo = new FrictionInfoForCore { OwnerSystem = newSystem };
				firstFrictionInfo = new FrictionInfoForCore { OwnerSystem = newSystem };
				secondCore.AddFrictionInfo(secondFrictionInfo);
				firstCore.AddFrictionInfo(firstFrictionInfo);

				newSystem.AddContactToSystem(contactPoint);
				newSystem.ContactAddedUpdatePairInfo(contactPoint);
				newSystem.AddCoreToSystem(firstCore);
				newSystem.AddCoreToSystem(secondCore);
				affectedFrictionSystem = newSystem;
			}
		}

		firstFrictionInfo.AddContactPoint(contactPoint);
		secondFrictionInfo.AddContactPoint(contactPoint);

		associatedFrictionSystem = affectedFrictionSystem;
		contactPoint.CalculateWorstCaseVirtualMass();

		SimulationUnit firstUnit, secondUnit;
		firstUnit = firstCore.SimulationUnitOfCore;
		secondUnit = secondCore.SimulationUnitOfCore;

		if (!(secondCore.PhysicallyUnmovable | firstCore.PhysicallyUnmovable))
		{
			if (firstUnit != secondUnit)
			{
				if (secondUnit == survivingSimulationUnit)
				{
					secondUnit.FuseWith(firstUnit);
					firstUnit.Delete();
				}
				else
				{
					firstUnit.FuseWith(secondUnit);
					secondUnit.Delete();
				}
			}
		}
		return contactPoint;
	}

	public virtual void DoImpact()
	{
		PhysicsEnvironment environment;
		environment = Environment;

		RealObject[] objects = new RealObject[2];

		for (int synapseIndex = 0; synapseIndex < 2; synapseIndex++)
		{
			RealSynapse synapse = this.GetSynapse(synapseIndex);
			RealObject realObject = synapse.LinkedObject;
			objects[synapseIndex] = realObject;
			realObject.ReviveObjectForSimulation();
		}

		for (int objectIndex = 0; objectIndex < 2; objectIndex++)
		{
			Core core = objects[objectIndex].PhysicalCore;
			if (core.MovementState.IsSimulated())
			{
				core.SynchronizeWithRotationZ();
			}
		}

		environment.MinDistanceEventTimestampReference++;

		LongTermImpactSolver.DoImpactOfTwoObjects(this, objects[0], objects[1]);
	}
}
