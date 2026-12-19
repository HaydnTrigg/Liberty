using Liberty.Physics.Collisions;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal class ImpactSystem
{
	private readonly PhysicsEnvironment _environment;
	private int _sumOfPushes;
	private List<Core> _pushedCores = new List<Core>();
	private List<Core> _knownCores = new List<Core>();
	private List<FrictionCorePair> _corePairs = new List<FrictionCorePair>();
	private readonly FrictionSystem _associatedFrictionSystem;

	public ImpactSystem(PhysicsEnvironment environment, FrictionSystem frictionSystem)
	{
		_environment = environment;
		_associatedFrictionSystem = frictionSystem;
	}

	private void AddKnownCoreToImpactSystem(Core newCore) => _knownCores.Add(newCore);

	private void AddPushedCoreToImpactSystem(Core newCore)
	{
		_pushedCores.Add(newCore);
		newCore.RequiredOldSyncInfo.WasPushedDuringImpactSystem = true;
	}

	private bool CoreWasAlreadyPushedInSystem(Core testCore) => testCore.RequiredOldSyncInfo.WasPushedDuringImpactSystem;

	private bool CoreIsAlreadyKnownToSystem(Core testCore)
	{
		object? syncInfo = testCore.OldSyncInfo;
		return (syncInfo != null);
	}

	public const int MaximumSystemPushNumber = 5000;

	private void CheckStartPair(FrictionCorePair startPair, ContactPoint startContact)
	{
		for (int contactIndex = startPair._contactPoints.Count - 1; contactIndex >= 0; contactIndex--)
		{
			ContactPoint contactPoint = startPair._contactPoints[contactIndex];
			if (startContact != contactPoint)
			{
				contactPoint.RecalculateFrictionValues();
				LongTermImpactSolver info = contactPoint.ContactInfo;
				contactPoint.ReadMaterialsForContactSituation(info);
				if (info.FrictionIsBroken)
				{
					_associatedFrictionSystem.DeleteContactPoint(contactPoint);
				}
			}
		}
	}

	public void InitializeAndSolveImpactSystem(MinDistance minDistance, FrictionCorePair startPair, ContactPoint startContact)
	{
		Core? firstStartCore = startContact.GetSynapse(0).OwnerObject.PhysicalCore;
		Core? secondStartCore = startContact.GetSynapse(1).OwnerObject.PhysicalCore;

		_sumOfPushes = 0;

		Core firstCore, secondCore;

		if (firstStartCore != null && !firstStartCore.PhysicallyUnmovable)
		{
			AddPushedCoreWithPairsExcept(firstStartCore, startPair);
		}

		firstCore = startPair.Cores[0];
		if (!firstCore.PhysicallyUnmovable)
		{
			AddKnownCoreToImpactSystem(firstCore);
		}

		if (secondStartCore != null && !secondStartCore.PhysicallyUnmovable)
		{
			AddPushedCoreWithPairsExcept(secondStartCore, startPair);
		}

		secondCore = startPair.Cores[1];
		if (!secondCore.PhysicallyUnmovable)
		{
			AddKnownCoreToImpactSystem(secondCore);
		}

		AddPairToImpactSystem(startPair);
		CheckStartPair(startPair, startContact);

		while (TestLoopAllPairs())
		{
			_sumOfPushes++;
			if (_sumOfPushes > MaximumSystemPushNumber)
			{
				minDistance.Delete();
				break;
			}
		}

		RecalculateAllAffectedCores();
	}

	private void AddPairToImpactSystem(FrictionCorePair newPair) => _corePairs.Add(newPair);

	private void SynchronizeCoreForImpactSystem(Core newCore)
	{
		if (newCore.MovementState.IsSimulated())
		{
			newCore.SynchronizeWithRotationZ();
		}
	}

	private void AddPushedCoreWithPairsExcept(Core newCore, FrictionCorePair? excludedPair)
	{
		AddPushedCoreToImpactSystem(newCore);

		for (int pairIndex = _associatedFrictionSystem.CorePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair corePair = _associatedFrictionSystem.CorePairs[pairIndex];
			if ((corePair.Cores[0] == newCore) || (corePair.Cores[1] == newCore))
			{
				if (corePair != excludedPair)
				{
					if (!PairIsAlreadyInSystem(corePair))
					{
						if (corePair.CheckAllContactPointsValid(_associatedFrictionSystem) > 0)
						{
							AddPairToImpactSystem(corePair);
						}
					}
				}
			}
		}
	}

	private bool PairIsAlreadyInSystem(FrictionCorePair testPair)
	{
		for (int pairIndex = _corePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair corePair = _corePairs[pairIndex];
			if (corePair == testPair)
			{
				return true;
			}
		}
		return false;
	}

	private bool TestLoopAllPairs()
	{
		ContactPoint? worstImpactContact = null;
		FrictionCorePair? associatedPair = null;
		float smallestDistance = MinDistanceSettings.Instance.MinimumFrictionDistance;
		for (int pairIndex = _corePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			FrictionCorePair corePair = _corePairs[pairIndex];
			bool firstUnmovable, secondUnmovable;
			firstUnmovable = corePair.Cores[0].PhysicallyUnmovable | corePair.Cores[0].TemporarilyUnmovable;
			secondUnmovable = corePair.Cores[1].PhysicallyUnmovable | corePair.Cores[1].TemporarilyUnmovable;
			if (firstUnmovable & secondUnmovable)
			{
				continue;
			}
			for (int contactIndex = corePair._contactPoints.Count - 1; contactIndex >= 0; contactIndex--)
			{
				ContactPoint contactPoint = corePair._contactPoints[contactIndex];
				if (!contactPoint.ContactInfo.CollisionTimeIsValid)
				{
					contactPoint.CalculateCollisionDistance();
				}
				if (contactPoint.ContactInfo.Impact.DistanceReachedInTime < smallestDistance)
				{
					smallestDistance = contactPoint.ContactInfo.Impact.DistanceReachedInTime;
					worstImpactContact = contactPoint;
					associatedPair = corePair;
				}
			}
		}

		if (worstImpactContact != null)
		{
			Core? core;
			for (int coreIndex = 1; coreIndex >= 0; coreIndex--)
			{
				core = worstImpactContact.ContactInfo.ContactCores[coreIndex];
				if (core != null)
				{
					if (!CoreIsAlreadyKnownToSystem(core))
					{
						AddKnownCoreToImpactSystem(core);
						SynchronizeCoreForImpactSystem(core);
					}
				}
			}

			Core?[] impactingCores = new Core?[2];
			worstImpactContact.ContactInfo.ImpactsWhileSystem++;

			worstImpactContact.ContactInfo.DoImpactLongTerm(impactingCores, worstImpactContact.ContactInfo.Impact.RescueSpeedAddon, worstImpactContact);

			for (int coreIndex = 1; coreIndex >= 0; coreIndex--)
			{
				core = impactingCores[coreIndex];
				if (core != null && !core.PhysicallyUnmovable)
				{
					if (!CoreWasAlreadyPushedInSystem(core))
					{
						AddPushedCoreWithPairsExcept(core, associatedPair);
					}
					else
					{
						InvalidateImpactContacts(core);
					}
				}
			}

			return true;
		}
		else
		{
			return false;
		}
	}

	private void InvalidateImpactContacts(Core core)
	{
		FrictionInfoForCore frictionInfo = core.RequireFrictionInfo(_associatedFrictionSystem);
		for (int contactIndex = frictionInfo.FrictionSprings.Count - 1; contactIndex >= 0; contactIndex--)
		{
			ContactPoint contactPoint = frictionInfo.FrictionSprings[contactIndex];
			contactPoint.ContactInfo.CollisionTimeIsValid = false;
		}
	}

	private void RecalculateAllAffectedCores()
	{
		for (int coreIndex = _knownCores.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core knownCore = _knownCores[coreIndex];
			if (!CoreWasAlreadyPushedInSystem(knownCore))
			{
				knownCore.UndoSynchronizeRotationZ();
			}
			knownCore.OldSyncInfo = null;
		}
		float deltaTimeTillNextPsi = _environment.TimeOfNextPsi - _environment.CurrentTime;
		List<HullManagerBase> activeHullManagers = new(256);

		for (int coreIndex = _pushedCores.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core pushedCore = _pushedCores[coreIndex];
			if (!pushedCore.PhysicallyUnmovable)
			{
				SimulationEvent simulationEvent = new SimulationEvent(_environment, deltaTimeTillNextPsi);
				NextPsiSolver solver = new NextPsiSolver(pushedCore);
				solver.CalculateNextPsiMatrix(simulationEvent, activeHullManagers);
				pushedCore.OldSyncInfo = null;
				InvalidateImpactContacts(pushedCore);
			}
		}
		NextPsiSolver.CommitAllHullManagers(activeHullManagers);
		for (int coreIndex = _pushedCores.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core pushedCore = _pushedCores[coreIndex];
			if (!pushedCore.PhysicallyUnmovable)
			{
				pushedCore.UpdateExactMinDistanceEventsOfCore();
			}
		}
	}
}
