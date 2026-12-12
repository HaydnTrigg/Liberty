using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class FrictionSystemEnergy : IIndependentController
{
	public FrictionSystem OwnerSystem;

	public virtual ControllerPriority GetControllerPriority() { return ControllerPriority.EnergyFriction; }

	public virtual void DoSimulationController(SimulationEvent simulationEvent, VectorList<Core> coreList)
	{
		if ((OwnerSystem._contactPointCount <= 1) && true)
		{
			ContactPoint contactPoint = OwnerSystem.GetFirstContactPoint();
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
