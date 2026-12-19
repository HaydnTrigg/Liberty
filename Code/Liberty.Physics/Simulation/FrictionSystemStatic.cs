using System.Diagnostics;
using Liberty.Physics.Collisions;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal class FrictionSystemStatic : IIndependentController
{
	public readonly FrictionSystem OwnerSystem;

	public FrictionSystemStatic(FrictionSystem ownerSystem) => OwnerSystem = ownerSystem;

	public virtual ControllerPriority GetControllerPriority() => ControllerPriority.StaticFriction;

	private void DoSimulationSingleFriction(SimulationEvent simulationEvent)
	{
		ContactPoint? contactPoint = OwnerSystem._firstContactPoint;
		Debug.Assert(contactPoint != null);

		contactPoint.StaticFrictionSingle(simulationEvent, MinDistanceSettings.Instance.FrictionDistance, 1.0f);

		if ((contactPoint._lastGapLength >= MinDistanceSettings.Instance.MaxDistanceForFriction) || (contactPoint.ContactInfo.FrictionIsBroken))
		{
			OwnerSystem.DeleteContactPoint(contactPoint);
			return;
		}
	}

	public virtual void DoSimulationController(SimulationEvent simulationEvent, List<Core> coreList)
	{
		if ((OwnerSystem._contactPointCount <= 1) && true)
		{
			DoSimulationSingleFriction(simulationEvent);
		}
		else
		{
			OwnerSystem.DoFrictionSystem(simulationEvent);
		}

		if (OwnerSystem._contactPointCount == 0)
		{
			OwnerSystem.Delete();
			simulationEvent.SimulatedUnit.UnionFindNeeded = true;
			return;
		}
		if (OwnerSystem.UnionFindNecessary)
		{
			OwnerSystem.UnionFindNecessary = false;
			Core? splitFather = OwnerSystem.UnionFindFrictionSystem();
			if (splitFather != null)
			{
				OwnerSystem.SplitFrictionSystem(splitFather);
				splitFather.SimulationUnitOfCore.UnionFindNeeded = true;
			}
		}
	}

	public virtual void CoreIsGoingToBeDeletedEvent(Core deletedCore)
	{
		FrictionCorePair pair;
		int pairIndex;
		for (pairIndex = OwnerSystem.CorePairs.Count - 1; pairIndex >= 0; pairIndex--)
		{
			pair = OwnerSystem.CorePairs[pairIndex];
			if ((pair.Cores[0] == deletedCore) || (pair.Cores[1] == deletedCore))
			{
				int contactIndex;
				for (contactIndex = pair._contactPoints.Count - 1; contactIndex >= 0; contactIndex--)
				{
					ContactPoint contactPoint = pair._contactPoints[contactIndex];
					this.OwnerSystem.DeleteContactPoint(contactPoint);
				}
			}
		}

		FrictionSystem frictionSystem = this.OwnerSystem;
		if (frictionSystem._contactPointCount == 0)
		{
			frictionSystem.Delete();
		}
	}
}
