using System.Diagnostics;
using Liberty.Physics.Collisions;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal class FrictionSystem : IDependentController
{
	public const int MaxFrictionMatrixSize = 150;

	public const int EaseEveryNthPsi = 5;

	private const float GravityAcceleration = 9.81f;

	private const float AllowedLiftHeight = 0.1f;

	internal PhysicsEnvironment _environment;

	internal readonly FrictionSystemStatic _staticController;
	internal readonly FrictionSystemEnergy _energyController;

	internal ContactPoint? _firstContactPoint;

	public List<Core> CoresOfFrictionSystem = new List<Core>();
	public List<Core> MovableCoresOfFrictionSystem = new List<Core>();
	public List<FrictionCorePair> CorePairs = new List<FrictionCorePair>();

	internal short _coreCount;
	internal short _contactPointCount;
	internal short _complexNotNecessaryCount;

	public bool UnionFindNecessary;

	public ContactPoint? GetNextContactPoint(ContactPoint contactPoint) => contactPoint._nextInFrictionSystem;
	public ContactPoint? GetPreviousContactPoint(ContactPoint contactPoint) => contactPoint._previousInFrictionSystem;

	public virtual ControllerPriority GetControllerPriority() => ControllerPriority.DynamicFriction;

	public FrictionSystem(PhysicsEnvironment environment)
	{
		_environment = environment;
		UnionFindNecessary = false;
		_firstContactPoint = null;
		_coreCount = 0;
		_contactPointCount = 0;

		_staticController = new FrictionSystemStatic(this);
		_energyController = new FrictionSystemEnergy(this);
	}

	public void Delete()
	{
	}

	public void RecalculateAllContactPoints()
	{
		for (int pairIndex = CorePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair corePair = CorePairs[pairIndex];
			float gainedEnergySum = 0.0f;

			for (int contactIndex = corePair._contactPoints.Count - 1; contactIndex >= 0; contactIndex--)
			{
				ContactPoint contactPoint = corePair._contactPoints[contactIndex];
				float oldGapLength = contactPoint._lastGapLength;
				contactPoint.RecalculateFrictionValues();
				float gapDecrease = oldGapLength - contactPoint._lastGapLength;
				gainedEnergySum += contactPoint._nowFrictionPressure * gapDecrease;
			}
			if (gainedEnergySum > 0.0f)
			{
				corePair.IntegratedAntiEnergy += gainedEnergySum;
			}
		}
	}

	public bool ContactRemovedUpdatePairInfo(ContactPoint oldContact)
	{
		FrictionCorePair? pairInfo;
		Core firstCore, secondCore;
		firstCore = oldContact.GetSynapse(0).OwnerObject.PhysicalCore;
		secondCore = oldContact.GetSynapse(1).OwnerObject.PhysicalCore;
		pairInfo = this.GetPairInfoForCores(firstCore, secondCore);
		if (pairInfo == null)
		{
			throw new UnreachableException();
		}

		pairInfo.RemoveContactPoint(oldContact);
		if (pairInfo.ContactPointCount == 0)
		{
			this.RemoveCorePair(pairInfo);
			return true;
		}
		else
		{
			return false;
		}
	}

	public void RemoveContactFromSystem(ContactPoint oldContact)
	{
		ContactPoint? previous = oldContact._previousInFrictionSystem;
		ContactPoint? following = oldContact._nextInFrictionSystem;
		if (following != null)
		{
			following._previousInFrictionSystem = previous;
		}
		if (previous != null)
		{
			previous._nextInFrictionSystem = following;
		}
		else
		{
			_firstContactPoint = following;
		}
		_contactPointCount--;
	}

	public void ContactAddedUpdatePairInfo(ContactPoint newContact)
	{
		FrictionCorePair? pairInfo;
		Core firstCore, secondCore;
		firstCore = newContact.GetSynapse(0).OwnerObject.PhysicalCore;
		secondCore = newContact.GetSynapse(1).OwnerObject.PhysicalCore;
		pairInfo = this.GetPairInfoForCores(firstCore, secondCore);
		if (pairInfo != null)
		{
			;
		}
		else
		{
			pairInfo = new FrictionCorePair();
			pairInfo.Cores[0] = firstCore;
			pairInfo.Cores[1] = secondCore;
			this.AddCorePair(pairInfo);
		}
		pairInfo.AddContactPoint(newContact);
	}

	public void AddContactToSystem(ContactPoint newContact)
	{
		newContact._frictionSystem = this;
		ContactPoint? first = _firstContactPoint;
		newContact._previousInFrictionSystem = null;
		newContact._nextInFrictionSystem = first;
		_firstContactPoint = newContact;
		if (first != null)
		{
			first._previousInFrictionSystem = newContact;
		}

		_contactPointCount++;
	}

	public void AddCoreToSystem(Core newCore)
	{
		CoresOfFrictionSystem.Add(newCore);
		if (!newCore.PhysicallyUnmovable)
		{
			MovableCoresOfFrictionSystem.Add(newCore);
			newCore.AddCoreController(_staticController);
			newCore.AddCoreController(this);
			newCore.AddCoreController(_energyController);
		}

		_coreCount++;
	}

	public void RemoveCoreFromSystem(Core oldCore)
	{
		if (!oldCore.PhysicallyUnmovable)
		{
			MovableCoresOfFrictionSystem.RemoveLast(oldCore);
			oldCore.RemoveCoreController(_energyController);
			oldCore.RemoveCoreController(this);
			oldCore.RemoveCoreController(_staticController);
		}
		CoresOfFrictionSystem.RemoveLast(oldCore);

		_coreCount--;
	}

	public int GetSupposedActiveContactCount()
	{
		int count = 0;
		ContactPoint? contactPoint;
		for (contactPoint = this._firstContactPoint; contactPoint != null; contactPoint = this.GetNextContactPoint(contactPoint))
		{
			if (contactPoint._hasNegativePullSince < 0)
			{
				count++;
			}
			else
			{
				return count;
			}
		}
		return count;
	}

	public void ReorderContactPointsForComplex()
	{
		int notInComplexCount = 0;
		ContactPoint? contactPoint, nextContactPoint;
		contactPoint = this._firstContactPoint;
		while (contactPoint != null)
		{
			nextContactPoint = this.GetNextContactPoint(contactPoint);

			if (true && ((contactPoint._lastGapLength >= MinDistanceSettings.Instance.MaxDistanceForFriction) ||
				(contactPoint.ContactInfo.FrictionIsBroken)))
			{
				this.DeleteContactPoint(contactPoint);
				contactPoint = nextContactPoint;
				continue;
			}

			if (contactPoint._lastGapLength > MinDistanceSettings.Instance.FrictionDistance + MinDistanceSettings.Instance.DistanceKeepersSafety)
			{
				Core firstCore, secondCore;
				firstCore = contactPoint.GetSynapse(0).OwnerObject.FrictionCore;
				secondCore = contactPoint.GetSynapse(1).OwnerObject.FrictionCore;

				bool firstAllowsPiling = firstCore.FastPilingAllowed;
				bool secondAllowsPiling = secondCore.FastPilingAllowed;
				if (firstAllowsPiling & secondAllowsPiling)
				{
					this.RemoveContactFromSystem(contactPoint);
					this.AddContactToSystem(contactPoint);
				}
			}

			contactPoint = nextContactPoint;
		}
		_complexNotNecessaryCount = (short)notInComplexCount;
	}

	public void SwapContactPoints(ContactPoint firstContact, ContactPoint secondContact)
	{
		if (_firstContactPoint == firstContact)
		{
			_firstContactPoint = secondContact;
		}

		if (firstContact._previousInFrictionSystem != null)
		{
			firstContact._previousInFrictionSystem._nextInFrictionSystem = secondContact;
		}
		if (secondContact._nextInFrictionSystem != null)
		{
			secondContact._nextInFrictionSystem._previousInFrictionSystem = firstContact;
		}
		firstContact._nextInFrictionSystem = secondContact._nextInFrictionSystem;
		secondContact._previousInFrictionSystem = firstContact._previousInFrictionSystem;
		firstContact._previousInFrictionSystem = secondContact;
		secondContact._nextInFrictionSystem = firstContact;
	}

	public void SortContactPointsByImportance()
	{
		ContactPoint? firstContact = this._firstContactPoint;
		ContactPoint? secondContact;
		if (firstContact == null)
		{
			return;
		}
		while (true)
		{
			secondContact = GetNextContactPoint(firstContact);
			if (secondContact == null)
			{
				break;
			}
			if (firstContact._hasNegativePullSince > secondContact._hasNegativePullSince)
			{
				SwapContactPoints(firstContact, secondContact);
				ContactPoint? previousContact;
				while ((previousContact = GetPreviousContactPoint(secondContact)) != null && (previousContact._hasNegativePullSince > secondContact._hasNegativePullSince))
				{
					SwapContactPoints(previousContact, secondContact);
				}
				secondContact = firstContact;
			}
			firstContact = secondContact;
		}
	}

	public bool CoreIsTerminalInSystem(Core testCore)
	{
		int movablePartnerCount = 0;
		for (int pairIndex = CorePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair pair = CorePairs[pairIndex];
			if ((pair.Cores[0] == testCore) || (pair.Cores[1] == testCore))
			{
				bool hasUnmovableCore = pair.Cores[0].PhysicallyUnmovable | pair.Cores[1].PhysicallyUnmovable;
				if (!hasUnmovableCore)
				{
					movablePartnerCount++;
				}
			}
		}
		if (movablePartnerCount > 1) return false;
		return true;
	}

	public void HandleOversizedMatrix()
	{
		Core core;
		int coreIndex;
		for (coreIndex = MovableCoresOfFrictionSystem.Count - 1; coreIndex >= 0; coreIndex--)
		{
			core = MovableCoresOfFrictionSystem[coreIndex];
			core.FastPilingAllowed = true;
			if (!this.CoreIsTerminalInSystem(core))
			{
				core.Speed.SetToZero();
				core.RotationSpeed.SetToZero();
			}
		}
	}

	public void DoFrictionSystem(SimulationEvent simulationEvent)
	{
		this.SortContactPointsByImportance();
		this.ReorderContactPointsForComplex();

		if ((_contactPointCount - _complexNotNecessaryCount) > MaxFrictionMatrixSize)
		{
			this.HandleOversizedMatrix();
			return;
		}

		FrictionSolver solver = new FrictionSolver(this, simulationEvent);

		solver.SetupContactInfos(this);
		int[] activeContactIndices = new int[_contactPointCount];

		int activeCount = solver.CalculateSolverPsi(this, activeContactIndices);
		solver.SolveLinearEquationAndPush(this, activeContactIndices, activeCount);
	}

	public float GetKineticEnergyOfSystem()
	{
		float sum = 0.0f;
		for (int coreIndex = CoresOfFrictionSystem.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = CoresOfFrictionSystem[coreIndex];
			FloatPoint speed = default, rotationSpeed = default;
			speed.Add(in core.Speed, in core.SpeedChange);
			rotationSpeed.Add(in core.RotationSpeed, in core.RotationSpeedChange);
			sum += core.GetEnergyOnTest(in speed, in rotationSpeed);
		}
		return sum;
	}

	public void ConfirmComplexPushes()
	{
		for (int coreIndex = MovableCoresOfFrictionSystem.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = MovableCoresOfFrictionSystem[coreIndex];
			core.CommitAllAsyncPushes();
		}
	}

	public void UndoComplexPushes()
	{
		for (int coreIndex = MovableCoresOfFrictionSystem.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = MovableCoresOfFrictionSystem[coreIndex];
			core.AbortAllAsyncPushes();
		}
	}

	public float GetMaxEnergyGain()
	{
		float sumGain = 0.0f;
		for (int coreIndex = CoresOfFrictionSystem.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = CoresOfFrictionSystem[coreIndex];
			if (!core.PhysicallyUnmovable)
			{
				float gravityForce = core.Mass * GravityAcceleration;
				sumGain += gravityForce * AllowedLiftHeight;
			}
		}
		return sumGain;
	}

	public void CalculateFrictionForces(SimulationEvent simulationEvent)
	{
		for (int pairIndex = CorePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair pair = CorePairs[pairIndex];
			pair.CalculateFrictionForces(simulationEvent);
		}
	}

	public void EaseFrictionForces()
	{
		for (int pairIndex = CorePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair pair = CorePairs[pairIndex];
			pair.NextEasePsiNumber--;
			if (pair.NextEasePsiNumber == 0)
			{
				FrictionSolver.EaseFrictionPair(pair);
				pair.NextEasePsiNumber = EaseEveryNthPsi;
			}
		}
	}

	public void DeleteContactPoint(ContactPoint contactPoint)
	{
		Core firstCore, secondCore;
		firstCore = contactPoint._synapses[0].OwnerObject.PhysicalCore;
		secondCore = contactPoint._synapses[1].OwnerObject.PhysicalCore;

		firstCore.ResetFreezeCheckValues();
		secondCore.ResetFreezeCheckValues();

		this.RemoveContactFromSystem(contactPoint);
		if (this.ContactRemovedUpdatePairInfo(contactPoint))
		{
			this.UnionFindNecessary = true;
		}
		FrictionInfoForCore firstInfo, secondInfo;
		firstInfo = firstCore.RequireFrictionInfo(this);
		secondInfo = secondCore.RequireFrictionInfo(this);

		firstInfo.RemoveContactPoint(contactPoint);
		if (firstInfo.ContactPointCount == 0)
		{
			firstCore.DeleteFrictionInfo(firstInfo);
			this.RemoveCoreFromSystem(firstCore);
			firstCore.SimulationUnitOfCore.UnionFindNeeded = true;
		}
		secondInfo.RemoveContactPoint(contactPoint);
		if (secondInfo.ContactPointCount == 0)
		{
			secondCore.DeleteFrictionInfo(secondInfo);
			this.RemoveCoreFromSystem(secondCore);
			secondCore.SimulationUnitOfCore.UnionFindNeeded = true;
		}

		for (int sideIndex = 0; sideIndex < 0; sideIndex++)
		{
			FrictionSynapse synapse = contactPoint.GetSynapse(sideIndex);
			if (synapse.Previous != null)
			{
				synapse.Previous.Next = synapse.Next;
			}
			else
			{
				synapse.OwnerObject.FrictionSynapses = synapse.Next;
			}
			if (synapse.Next != null)
			{
				synapse.Next.Previous = synapse.Previous;
			}
		}

		contactPoint.Delete();
	}

	public void ApplyRealFriction(SimulationEvent simulationEvent)
	{
		this.CalculateFrictionForces(simulationEvent);
		this.EaseFrictionForces();
	}

	public void MergeFrictionSystem(FrictionSystem secondSystem)
	{
		FrictionSystem firstSystem = this;

		ContactPoint? contactPoint, nextContactPoint;
		contactPoint = secondSystem._firstContactPoint;

		while (contactPoint != null)
		{
			nextContactPoint = secondSystem.GetNextContactPoint(contactPoint);
			secondSystem.RemoveContactFromSystem(contactPoint);
			secondSystem.ContactRemovedUpdatePairInfo(contactPoint);
			firstSystem.AddContactToSystem(contactPoint);
			firstSystem.ContactAddedUpdatePairInfo(contactPoint);
			contactPoint = nextContactPoint;
		}

		for (int coreIndex = secondSystem.CoresOfFrictionSystem.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = secondSystem.CoresOfFrictionSystem[coreIndex];
			FrictionInfoForCore secondSystemInfo = core.RequireFrictionInfo(secondSystem);
			FrictionInfoForCore? firstSystemInfo = core.GetFrictionInfo(firstSystem);
			if (firstSystemInfo != null)
			{
				for (int springIndex = secondSystemInfo.FrictionSprings.Count - 1; springIndex >= 0; springIndex--)
				{
					contactPoint = secondSystemInfo.FrictionSprings[springIndex];
					firstSystemInfo.AddContactPoint(contactPoint);
					secondSystemInfo.RemoveContactPoint(contactPoint);
				}
				core.DeleteFrictionInfo(secondSystemInfo);
			}
			else
			{
				core.UnlinkFrictionInfo(secondSystemInfo);
				secondSystemInfo.OwnerSystem = firstSystem;
				core.AddFrictionInfo(secondSystemInfo);
				secondSystem.RemoveCoreFromSystem(core);
				firstSystem.AddCoreToSystem(core);
			}
		}

		secondSystem.Delete();
	}

	public void AddCorePair(FrictionCorePair pair) => CorePairs.Add(pair);

	public void RemoveCorePair(FrictionCorePair pair) => CorePairs.RemoveLast(pair);

	public FrictionCorePair? GetPairInfoForCores(Core firstCore, Core secondCore)
	{
		for (int pairIndex = CorePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair pair = CorePairs[pairIndex];
			if ((pair.Cores[0] == firstCore) || (pair.Cores[1] == firstCore))
			{
				if ((pair.Cores[0] == secondCore) || (pair.Cores[1] == secondCore))
					return pair;
			}
		}
		return null;
	}

	public Core? UnionFindFrictionSystem()
	{
		FrictionSystem frictionSystem = this;

		for (int coreIndex = frictionSystem.CoresOfFrictionSystem.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = frictionSystem.CoresOfFrictionSystem[coreIndex];
			core.UnionFindParent = null;
		}

		for (int pairIndex = frictionSystem.CorePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair pair = frictionSystem.CorePairs[pairIndex];
			Core firstCore, secondCore;
			firstCore = pair.Cores[0];
			secondCore = pair.Cores[1];
			if (firstCore.PhysicallyUnmovable || secondCore.PhysicallyUnmovable)
			{
				continue;
			}
			firstCore = firstCore.UnionFindGetFather();
			secondCore = secondCore.UnionFindGetFather();
			if (firstCore != secondCore)
			{
				secondCore.UnionFindParent = firstCore;
			}
		}

		Core? firstFather = null, secondFather = null;

		for (int coreIndex = frictionSystem.CoresOfFrictionSystem.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = frictionSystem.CoresOfFrictionSystem[coreIndex];
			if (!core.PhysicallyUnmovable)
			{
				firstFather = core.UnionFindGetFather();
			}
		}

		for (int coreIndex = frictionSystem.CoresOfFrictionSystem.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = frictionSystem.CoresOfFrictionSystem[coreIndex];
			if (core.PhysicallyUnmovable)
			{
				continue;
			}
			Core testFather = core.UnionFindGetFather();
			if (testFather != firstFather)
			{
				secondFather = testFather;
			}
		}

		return secondFather;
	}

	public void SplitFrictionSystem(Core splitFather)
	{
		FrictionSystem frictionSystem = this;

		FrictionSystem newSystem = new FrictionSystem(_environment);

		for (int coreIndex = frictionSystem.CoresOfFrictionSystem.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = frictionSystem.CoresOfFrictionSystem[coreIndex];
			if (core.PhysicallyUnmovable)
			{
				FrictionInfoForCore frictionInfo = new FrictionInfoForCore { OwnerSystem = newSystem };
				newSystem.AddCoreToSystem(core);
				core.AddFrictionInfo(frictionInfo);
			}
			else
			{
				if (core.UnionFindGetFather() == splitFather)
				{
					frictionSystem.RemoveCoreFromSystem(core);
					newSystem.AddCoreToSystem(core);
					FrictionInfoForCore frictionInfo = core.RequireFrictionInfo(frictionSystem);
					frictionInfo.OwnerSystem = newSystem;
				}
			}
		}

		for (int pairIndex = frictionSystem.CorePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair pair = frictionSystem.CorePairs[pairIndex];
			Core identifyingCore = pair.Cores[0];
			Core otherCore = pair.Cores[1];
			FrictionInfoForCore? oldSystemInfo = null, newSystemInfo = null;
			if (identifyingCore.PhysicallyUnmovable)
			{
				Core swappedCore;
				swappedCore = otherCore;
				otherCore = identifyingCore;
				identifyingCore = swappedCore;
			}
			if (otherCore.PhysicallyUnmovable)
			{
				oldSystemInfo = otherCore.GetFrictionInfo(frictionSystem);
				newSystemInfo = otherCore.GetFrictionInfo(newSystem);
			}

			if (identifyingCore.UnionFindGetFather() == splitFather)
			{
				frictionSystem.RemoveCorePair(pair);
				newSystem.AddCorePair(pair);
				for (int contactIndex = pair._contactPoints.Count - 1; contactIndex >= 0; contactIndex--)
				{
					ContactPoint contactPoint = pair._contactPoints[contactIndex];
					bool foundMine = false;
					ContactPoint? systemContactPoint;
					for (systemContactPoint = frictionSystem._firstContactPoint; systemContactPoint != null; systemContactPoint = frictionSystem.GetNextContactPoint(systemContactPoint))
					{
						if (systemContactPoint == contactPoint)
						{
							foundMine = true;
						}
					}
					if (!foundMine)
					{
						throw new UnreachableException();
					}
					frictionSystem.RemoveContactFromSystem(contactPoint);
					newSystem.AddContactToSystem(contactPoint);
					if (oldSystemInfo != null)
					{
						oldSystemInfo.RemoveContactPoint(contactPoint);
						Debug.Assert(newSystemInfo != null);
						newSystemInfo.AddContactPoint(contactPoint);
					}
				}
			}
		}

		for (int coreIndex = frictionSystem.CoresOfFrictionSystem.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = frictionSystem.CoresOfFrictionSystem[coreIndex];
			if (core.PhysicallyUnmovable)
			{
				FrictionInfoForCore newSystemInfo = core.RequireFrictionInfo(newSystem);
				FrictionInfoForCore oldSystemInfo = core.RequireFrictionInfo(frictionSystem);
				if (newSystemInfo.ContactPointCount == 0)
				{
					core.DeleteFrictionInfo(newSystemInfo);
					newSystem.RemoveCoreFromSystem(core);
				}
				if (oldSystemInfo.ContactPointCount == 0)
				{
					core.DeleteFrictionInfo(oldSystemInfo);
					frictionSystem.RemoveCoreFromSystem(core);
				}
			}
		}

		if (newSystem._coreCount < 2)
		{
			Core core = newSystem.CoresOfFrictionSystem[0];
			core.DeleteFrictionInfo(core.RequireFrictionInfo(newSystem));
			newSystem.Delete();
			return;
		}
		if (frictionSystem._coreCount < 2)
		{
			Core core = frictionSystem.CoresOfFrictionSystem[0];
			core.DeleteFrictionInfo(core.RequireFrictionInfo(frictionSystem));
			frictionSystem.Delete();
			return;
		}
		Core? nextSplitFather = frictionSystem.UnionFindFrictionSystem();
		if (nextSplitFather != null)
		{
			frictionSystem.SplitFrictionSystem(nextSplitFather);
		}
	}

	public void RemoveEnergyGainedByRealFriction()
	{
		for (int pairIndex = CorePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair pair = CorePairs[pairIndex];
			pair.RemoveEnergyGainedByRealFriction();
		}
	}

	public void ClearIntegratedAntiEnergy()
	{
		for (int pairIndex = CorePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair pair = CorePairs[pairIndex];
			pair.IntegratedAntiEnergy = 0.0f;
		}
	}

	public FrictionCorePair? FindPairOfCores(Core firstCore, Core secondCore)
	{
		for (int pairIndex = CorePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair pair = CorePairs[pairIndex];
			if (((pair.Cores[0] == firstCore) && (pair.Cores[1] == secondCore)) || ((pair.Cores[0] == secondCore) && (pair.Cores[1] == firstCore)))
			{
				return pair;
			}
		}
		return null;
	}

	public virtual List<Core> GetAssociatedControlledCores() => MovableCoresOfFrictionSystem;

	public virtual void DoSimulationController(SimulationEvent simulationEvent, List<Core> coreList)
	{
		if ((_contactPointCount <= 1) && true)
		{
			ContactPoint? contactPoint = this._firstContactPoint;
			Debug.Assert(contactPoint != null);

			float maxLocalSpringLength = contactPoint.GetPossibleFrictionSlideWay() * simulationEvent.DeltaTime * simulationEvent.DeltaTime;

			contactPoint.ClipPretension(maxLocalSpringLength);

			contactPoint.ApplyFrictionLocalConstraint2d(simulationEvent);

			return;
		}
		ApplyRealFriction(simulationEvent);
	}

	public virtual void CoreIsGoingToBeDeletedEvent(Core core)
	{
	}
}
