using System.Diagnostics;
using Liberty.Physics.Collisions;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class FrictionSystemStatic : IIndependentController
{
	public readonly FrictionSystem OwnerSystem;

	public FrictionSystemStatic(FrictionSystem ownerSystem) { OwnerSystem = ownerSystem; }

	public virtual ControllerPriority GetControllerPriority() { return ControllerPriority.StaticFriction; }

	private void DoSimulationSingleFriction(SimulationEvent simulationEvent)
	{
		ContactPoint? contactPoint = OwnerSystem.GetFirstContactPoint();
		Debug.Assert(contactPoint != null);

		contactPoint.StaticFrictionSingle(simulationEvent, MinDistanceSettings.Instance.FrictionDistance, 1.0f);

		if ((contactPoint.GetGapLength() >= MinDistanceSettings.Instance.MaxDistanceForFriction) || (contactPoint.GetContactInfo().FrictionIsBroken))
		{
			OwnerSystem.DeleteContactPoint(contactPoint);
			return;
		}
	}

	public virtual void DoSimulationController(SimulationEvent simulationEvent, VectorList<Core> coreList)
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
		for (pairIndex = OwnerSystem.CorePairs.Count() - 1; pairIndex >= 0; pairIndex--)
		{
			pair = OwnerSystem.CorePairs.ElementAt(pairIndex);
			if ((pair.Cores[0] == deletedCore) || (pair.Cores[1] == deletedCore))
			{
				int contactIndex;
				for (contactIndex = pair._contactPoints.Count() - 1; contactIndex >= 0; contactIndex--)
				{
					ContactPoint contactPoint = pair._contactPoints.ElementAt(contactIndex);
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
