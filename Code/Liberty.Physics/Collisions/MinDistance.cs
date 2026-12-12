using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class MinDistance : MinDistanceBase
{
	protected internal int RecalculationTimeCode;

	public MinDistance Next;
	public MinDistance Previous;

	public RealSynapse GetSynapse(int synapseIndex) { return (RealSynapse)Synapses[synapseIndex]; }
	public RealSynapse GetSortedSynapse(int sortedIndex) { return (RealSynapse)Synapses[SynapseSortFlag ^ sortedIndex]; }
	public float GetCollisionDistance() { return MinDistanceSettings.Instance.CollisionDistances[CollisionDistanceSelector]; }

	public virtual bool IsRecursive() { return false; }

	public PhysicsEnvironment GetEnvironment() { return GetSynapse(0).GetObject().GetEnvironment(); }

	private static bool IsCollisionEvent(CollisionType eventType) { return ((int)eventType & 0x0f) == 0; }

	protected internal virtual void MinDistanceRescuePush()
	{
		RealObject firstObject = GetSynapse(0).GetObject();
		RealObject secondObject = GetSynapse(1).GetObject();

		firstObject.GetEnvironment().GetAnomalyManager().InterPenetration(this, firstObject, secondObject);
	}

	public MinDistanceRecalculationType RecalculateInvalidMinDistance()
	{
		int timeCode = this.GetEnvironment().GetCurrentTimeCode();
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
			throw PhysicsLog.FatalError();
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
		int timeCode = this.GetEnvironment().GetCurrentTimeCode();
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
				throw PhysicsLog.FatalError();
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

	internal static Collision s_currentImpactMinDistance = null;
	internal static Collision s_deleteAfterImpact = null;
	internal static int s_updateExactMinDistanceEventsCount = 0;
	internal static bool HoldsImpactMinDistance(Collision collision)
	{
		for (Collision holder = s_currentImpactMinDistance; holder != null; holder = holder.Delegator as Collision)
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
		SerialNumber = environment.GetNextSerialNumber();
		RecalculationTimeCode = 0;
	}

	protected override void Destruct()
	{
		PhysicsEnvironment environment = GetMinDistanceSynapse(0).GetObject().GetEnvironment();

		MinDistanceManager manager = environment.GetMinDistanceManager();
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

		minDistance.GetSynapse(0).GetObject().GetSurfaceManager().RemoveReferenceToLedge();
		minDistance.GetSynapse(1).GetObject().GetSurfaceManager().RemoveReferenceToLedge();

		Delegator.CollisionIsGoingToBeDeletedEvent(this);

		base.Destruct();
	}

	public void InitializeMinDistance(RealObject firstObject, RealObject secondObject, CompactEdge firstEdge, CompactEdge secondEdge)
	{
		RealSynapse firstSynapse = this.GetSynapse(0);
		RealSynapse secondSynapse = this.GetSynapse(1);

		switch (secondObject.GetObjectType())
		{
			case ObjectType.Polygon:
				secondSynapse.InitializeSynapse(this, secondObject, secondEdge, SynapsePolygonStatus.Point);
				secondObject.GetSurfaceManager().AddReferenceToLedge();
				break;
			case ObjectType.Ball:
				if (firstObject.GetObjectType() == ObjectType.Ball)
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
				secondSynapse.InitializeSynapse(this, secondObject, secondEdge, SynapsePolygonStatus.Ball);
				break;
			default:
				throw PhysicsLog.FatalError();
		}
		switch (firstObject.GetObjectType())
		{
			case ObjectType.Polygon:
				firstSynapse.InitializeSynapse(this, firstObject, firstEdge, SynapsePolygonStatus.Point);
				firstObject.GetSurfaceManager().AddReferenceToLedge();
				break;
			case ObjectType.Ball:
				firstSynapse.InitializeSynapse(this, firstObject, firstEdge, SynapsePolygonStatus.Ball);
				break;
			default:
				throw PhysicsLog.FatalError();
		}

		firstSynapse.SetOwnerMinDistance(this);
		secondSynapse.SetOwnerMinDistance(this);

		this.SumExtraRadius = firstObject.GetExtraRadius() + secondObject.GetExtraRadius();

		MinDistanceManager manager = firstObject.GetEnvironment().GetMinDistanceManager();

		if (firstObject.GetControllerPhantom() != null || secondObject.GetControllerPhantom() != null)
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
		Core firstCore = firstSynapse.GetCore();
		Core secondCore = secondSynapse.GetCore();
		PhysicsEnvironment environment = GetEnvironment();

		MinDistanceEventSolver eventSolver = new MinDistanceEventSolver();
		{
			eventSolver.SumMaxSurfaceRotationSpeed = firstCore.MaxSurfaceRotationSpeed + secondCore.MaxSurfaceRotationSpeed;
			eventSolver.WorstCaseSpeed = eventSolver.SumMaxSurfaceRotationSpeed + firstCore.CurrentSpeed + secondCore.CurrentSpeed + 2.0f * NumericLimits.FloatEpsilon;
		}

		if (this.MinListIndex != MinList.Unused)
		{
			TimeManager timeManager = environment.GetTimeManager();
			timeManager.RemoveEvent(this);
			this.MinListIndex = MinList.Unused;
		}

		{
			float collisionDistance = this.GetCollisionDistance();
			float hullCheckLength = collisionDistance + environment.GetDeltaPsiTime() * eventSolver.WorstCaseSpeed * 2.1f;
			MinDistanceManager manager = environment.GetMinDistanceManager();

			if (GetLength() > hullCheckLength)
			{
				if (allowHullConversion)
				{
					manager.RemoveExactMinDistance(this);
					MinDistanceManager.InsertHullMinDistance(this, GetLength() - collisionDistance);
				}
				return;
			}
		}

		{
			eventSolver.ProjectedCenterSpeed = secondCore.Speed.DotProduct(in ContactPlane) - firstCore.Speed.DotProduct(in ContactPlane);

			float firstProjectedRotationSpeed = ContactPlane.DotProduct(in firstCore.RotationAxisWorldSpace);
			firstProjectedRotationSpeed *= firstProjectedRotationSpeed;
			firstProjectedRotationSpeed = MathF.Sqrt(1.001f - firstProjectedRotationSpeed) * firstCore.MaxSurfaceRotationSpeed;

			float secondProjectedRotationSpeed = ContactPlane.DotProduct(in secondCore.RotationAxisWorldSpace);
			secondProjectedRotationSpeed *= secondProjectedRotationSpeed;
			secondProjectedRotationSpeed = MathF.Sqrt(1.001f - secondProjectedRotationSpeed) * secondCore.MaxSurfaceRotationSpeed;
			eventSolver.MaxCollisionSpeed = firstProjectedRotationSpeed + secondProjectedRotationSpeed + eventSolver.ProjectedCenterSpeed;
			eventSolver.CurrentTime = environment.GetCurrentTime();
			eventSolver.MaxTime = environment.GetNextPsiTime();
		}

		float length = GetLength();

		if (eventSolver.MaxCollisionSpeed < MinDistanceSettings.Instance.SpeedAfterKeeperDistance)
		{
			if (eventSolver.MaxCollisionSpeed < NumericLimits.DoubleEpsilon)
			{
				return;
			}
		}

		float timeToNextPsi = eventSolver.MaxTime - eventSolver.CurrentTime;
		float maxApproach = timeToNextPsi * eventSolver.MaxCollisionSpeed;
		float safetyDistance = this.GetCollisionDistance() + maxApproach;

		if (length >= safetyDistance)
		{
			return;
		}

		if (this.Function == MinDistanceFunction.Phantom)
		{
			return;
		}

		eventSolver.TargetMinDistance = this;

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
							nextEventTime = environment.GetCurrentTime() + distanceAboveRealCollision / eventSolver.WorstCaseSpeed +
								(MinDistanceSettings.Instance.EventQueueMinDeltaTimeBase * 1e-4f) * environment.GetDeltaPsiTime();
						}
						else
						{
							nextEventTime = environment.GetCurrentTime() + (MinDistanceSettings.Instance.EventQueueMinDeltaTimeBase * 1e-3f)
								* environment.GetDeltaPsiTime();
						}
					}
					else
					{
						if (distanceAboveRealCollision >= NumericLimits.DoubleResolution)
						{
							nextEventTime = environment.GetCurrentTime() + 0.1f * distanceAboveRealCollision / eventSolver.WorstCaseSpeed
								+ (MinDistanceSettings.Instance.EventQueueMinDeltaTimeBase * 1e-7f) * environment.GetDeltaPsiTime();
						}
						else
						{
							nextEventTime = environment.GetCurrentTime() + (MinDistanceSettings.Instance.EventQueueMinDeltaTimeBase * 1e-5f)
								* environment.GetDeltaPsiTime();
						}
					}

					if (nextEventTime - environment.GetNextPsiTime() >= 0.0f)
						return;
				}
			}

			TimeManager eventTimeManager = environment.GetTimeManager();

			{
				float eventTime = nextEventTime - eventTimeManager.BaseTime;
				this.MinListIndex = (int)eventTimeManager.EventsByTime.Add(this, eventTime);
			}

			this.NextEventType = eventSolver.EventTypeOut;
		}
	}

	protected internal void HullManagerIsReset(float hullTimeShift, float centerHullTimeShift)
	{
		SumAngularHullTime += hullTimeShift - centerHullTimeShift;
	}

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

		RealObject firstObject = firstSynapse.GetObject();
		RealObject secondObject = secondSynapse.GetObject();
		HullManager firstHullManager = firstObject.GetHullManager();
		HullManager secondHullManager = secondObject.GetHullManager();

		Core firstCore = firstObject.GetCore();

		Core secondCore = secondObject.GetCore();

		PhysicsTime currentTime = firstObject.GetEnvironment().GetCurrentTime();
		FloatPoint firstCenter = default; firstCore.CalculatePositionAt(currentTime, ref firstCenter);
		FloatPoint secondCenter = default; secondCore.CalculatePositionAt(currentTime, ref secondCenter);

		FloatPoint centerDifference = default; centerDifference.Subtract(in firstCenter, in secondCenter);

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

			float estimatedDistance = this.GetLength() - angularMovement - deltaCenterDistance + hullIntrusionValue;
			const float LookAheadFactor = 6.0f;

			if (estimatedDistance > totalSpeed * firstObject.GetEnvironment().GetDeltaPsiTime() * LookAheadFactor)
			{
				this.SumAngularHullTime = sumAngularHullTime;
				this.ContactDotCenterDifference = newContactDotCenterDifference;
				this.Length = estimatedDistance - hullIntrusionValue;

				float distanceFactor = estimatedDistance / totalSpeed;
				float firstHullDistance = distanceFactor * firstSpeed;
				float secondHullDistance = distanceFactor * secondSpeed;

				firstSynapse.GetHullManager().UpdateSynapse(firstSynapse, currentTime, firstHullDistance);
				secondSynapse.GetHullManager().UpdateSynapse(secondSynapse, currentTime, secondHullDistance);
				return;
			}
		}

		MinDistanceManager manager = firstObject.GetEnvironment().GetMinDistanceManager();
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
				float length = minDistance.GetLength();
				float impactDistance = this.GetCollisionDistance() + MinDistanceSettings.Instance.MinDistanceChangeForceDistance;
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

	public ContactPoint TryToGenerateManagedFriction(ref FrictionSystem associatedFrictionSystem, ref bool hasNewContact, SimulationUnit survivingSimulationUnit, bool recalculateFrictionValues)
	{
		MinDistance minDistance = this;
		RealObject firstObject = GetSortedSynapse(0).LinkedObject;
		RealObject secondObject = GetSortedSynapse(1).LinkedObject;

		FrictionSystem firstFrictionSystem, secondFrictionSystem;
		FrictionInfoForCore firstFrictionInfo, secondFrictionInfo;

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
		ContactPoint contactPoint;
		bool wasGenerated = false;

		contactPoint = FrictionManager.GenerateContactPoint(minDistance, ref wasGenerated);
		if (contactPoint == null)
		{
			hasNewContact = false;
			return null;
		}
		{
			if (!wasGenerated)
			{
				associatedFrictionSystem = firstFrictionInfo.OwnerSystem;
				hasNewContact = false;
				if (recalculateFrictionValues)
				{
					contactPoint.RecalculateFrictionValues();
					contactPoint.ReadMaterialsForContactSituation(contactPoint._contactInfo);
				}
				return contactPoint;
			}
		}
		if (recalculateFrictionValues)
		{
			contactPoint.RecalculateFrictionValues();
			contactPoint.ReadMaterialsForContactSituation(contactPoint._contactInfo);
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
				bool systemsFused = false;
				if (!secondCore.PhysicallyUnmovable)
				{
					secondFrictionInfo = secondCore.GetMovableCoreFrictionInfo();
					if (secondFrictionInfo != null)
					{
						firstFrictionSystem.MergeFrictionSystem(secondFrictionInfo.OwnerSystem);
						systemsFused = true;
					}
				}
				if (!systemsFused)
				{
					secondFrictionInfo = new FrictionInfoForCore();
					secondFrictionInfo.OwnerSystem = firstFrictionSystem;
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
			firstFrictionInfo = new FrictionInfoForCore();

			secondFrictionInfo = !secondCore.PhysicallyUnmovable ? secondCore.GetMovableCoreFrictionInfo() : null;
			if (secondFrictionInfo != null)
			{
				secondFrictionSystem = secondFrictionInfo.OwnerSystem;
				firstFrictionInfo.OwnerSystem = secondFrictionSystem;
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
				secondFrictionInfo = new FrictionInfoForCore();
				firstFrictionInfo.OwnerSystem = newSystem;
				secondFrictionInfo.OwnerSystem = newSystem;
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
		environment = GetEnvironment();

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
			Core core = objects[objectIndex].GetCore();
			if (core.MovementState.IsSimulated())
			{
				core.SynchronizeWithRotationZ();
			}
		}

		environment._minDistanceEventTimestampReference++;

		LongTermImpactSolver.DoImpactOfTwoObjects(this, objects[0], objects[1]);
	}
}
