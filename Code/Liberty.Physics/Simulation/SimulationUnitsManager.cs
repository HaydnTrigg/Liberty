using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class SimulationUnitsManager
{
	public const int SlotCount = 100;

	public SimulationUnit[] UnitSlots = new SimulationUnit[SlotCount];
	public SimulationUnit StillSlot;

	public SimulationUnitsManager()
	{
		UnitSlots[0] = null;
		StillSlot = null;
	}

	public void AddUnitToSlot(SimulationUnit simulationUnit, ref SimulationUnit slot)
	{
		SimulationUnit firstUnit = slot;
		simulationUnit.NextUnit = firstUnit;
		if (firstUnit != null)
		{
			firstUnit.PreviousUnit = simulationUnit;
		}
		simulationUnit.PreviousUnit = null;
		slot = simulationUnit;
	}

	public void AddUnitToManager(SimulationUnit simulationUnit)
	{
		ref SimulationUnit slot = ref (simulationUnit.GetUnitMovementType() < MovementType.NotSimulated ? ref UnitSlots[0] : ref StillSlot);
		AddUnitToSlot(simulationUnit, ref slot);
	}

	public void RemoveUnitFromSlot(SimulationUnit simulationUnit, ref SimulationUnit slot)
	{
		SimulationUnit previousUnit, nextUnit;
		previousUnit = simulationUnit.PreviousUnit;
		nextUnit = simulationUnit.NextUnit;

		if (previousUnit != null)
		{
			previousUnit.NextUnit = nextUnit;
		}
		else
		{
			slot = nextUnit;
		}
		if (nextUnit != null)
		{
			nextUnit.PreviousUnit = previousUnit;
		}
	}

	public void RemoveUnitFromManager(SimulationUnit simulationUnit)
	{
		ref SimulationUnit slot = ref (simulationUnit.GetUnitMovementType() < MovementType.NotSimulated ? ref UnitSlots[0] : ref StillSlot);
		RemoveUnitFromSlot(simulationUnit, ref slot);
	}

	public void SimulateUnitsPsi(PhysicsEnvironment environment, VectorList<Core> touchedCores)
	{
		SimulationUnit unit;
		SimulationUnit nextUnit;
		SimulationUnit secondNextUnit;
		SimulationUnit thirdNextUnit;

		SimulationUnitsManager manager = this;
		SimulationEvent simulationEvent = new SimulationEvent(environment);

		unit = manager.UnitSlots[0];
		if (unit != null)
		{
			nextUnit = unit.NextUnit;
			if (nextUnit != null)
			{
				secondNextUnit = nextUnit.NextUnit;
				if (secondNextUnit != null)
				{
					thirdNextUnit = secondNextUnit.NextUnit;

					while (thirdNextUnit != null)
					{
						unit.SimulatePsi(simulationEvent, touchedCores);

						unit = nextUnit;
						nextUnit = secondNextUnit;
						secondNextUnit = thirdNextUnit;
						thirdNextUnit = thirdNextUnit.NextUnit;
					}
					secondNextUnit.SimulatePsi(simulationEvent, touchedCores);
				}
				nextUnit.SimulatePsi(simulationEvent, touchedCores);
			}
			unit.SimulatePsi(simulationEvent, touchedCores);
		}
	}
}
