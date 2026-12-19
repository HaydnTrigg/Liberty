using System.Diagnostics;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal class FrictionSystemEnergy : IIndependentController
{
	public readonly FrictionSystem OwnerSystem;

	public FrictionSystemEnergy(FrictionSystem ownerSystem) => OwnerSystem = ownerSystem;

	public virtual ControllerPriority GetControllerPriority() => ControllerPriority.EnergyFriction;

	public virtual void DoSimulationController(SimulationEvent simulationEvent, List<Core> coreList)
	{
		if ((OwnerSystem._contactPointCount <= 1) && true)
		{
			ContactPoint? contactPoint = OwnerSystem._firstContactPoint;
			Debug.Assert(contactPoint != null);
			contactPoint.RecalculateFrictionValues();
			return;
		}

		OwnerSystem.RecalculateAllContactPoints();
		if (simulationEvent.SimulatedUnit.JustSlowedDown)
		{
			OwnerSystem.ClearIntegratedAntiEnergy();
		}
		if (!simulationEvent.SimulatedUnit.HasFastObjects)
		{
			OwnerSystem.RemoveEnergyGainedByRealFriction();
		}
	}

	public virtual void CoreIsGoingToBeDeletedEvent(Core core)
	{
	}
}
