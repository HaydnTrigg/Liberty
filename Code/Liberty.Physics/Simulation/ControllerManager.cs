using System.Diagnostics;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal static class ControllerManager
{
	public static void RemoveControllerFromEnvironment(IDependentController controller, bool silently)
	{
		List<Core> controlledCores = controller.GetAssociatedControlledCores();

		SimulationUnit? referenceUnit = null;
		int coreIndex;
		for (coreIndex = controlledCores.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = controlledCores[coreIndex];
			core.RemoveCoreController(controller);
			referenceUnit = core.SimulationUnitOfCore;
		}
		if (referenceUnit != null)
		{
			referenceUnit.UnionFindNeeded = true;
			if (!silently)
			{
				referenceUnit.EnsureInSimulation();
			}
		}
	}

	public static void EnsureControllerInSimulation(IDependentController controller)
	{
		List<Core> controlledCores = controller.GetAssociatedControlledCores();
		if (controlledCores.Count > 0)
		{
			controlledCores[0].SimulationUnitOfCore.EnsureInSimulation();
		}
	}

	public static void AnnounceControllerToEnvironment(PhysicsEnvironment environment, IDependentController controller)
	{
		List<Core> controlledCores = controller.GetAssociatedControlledCores();

		SimulationUnit? referenceUnit = null;
		bool didFusion = false;
		bool anyCoreAwake = false;

		int coreIndex;
		for (coreIndex = controlledCores.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core controlledCore = controlledCores[coreIndex];
			if (!controlledCore.PhysicallyUnmovable)
			{
				anyCoreAwake |= controlledCore.MovementState is not (MovementType.NotSimulated or MovementType.StaticPhantom);
				SimulationUnit? coreUnit = controlledCore.SimulationUnitOfCore;
				if (referenceUnit != null)
				{
					if (coreUnit != referenceUnit)
					{
						referenceUnit.AbsorbCores(coreUnit);
						coreUnit.Delete();
						didFusion = true;
					}
				}
				else
				{
					referenceUnit = coreUnit;
				}

				controlledCore.AddCoreController(controller);
			}
		}

		if (didFusion)
		{
			Debug.Assert(referenceUnit != null);
			referenceUnit.ClearRedundants();
			referenceUnit.CalculateRedundants();
		}

		if (anyCoreAwake)
		{
			Debug.Assert(referenceUnit != null);
			referenceUnit.ReviveForSimulation(environment);
		}
	}
}
