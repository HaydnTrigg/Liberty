using System.Diagnostics;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class ControllerManager
{
	public PhysicsEnvironment Environment;

	public ControllerManager(PhysicsEnvironment environment) { Environment = environment; }

	public void EnsureCoreInSimulation(Core core)
	{
		core.EnsureCoreInSimulationDelayed();
	}

	public static void RemoveControllerFromEnvironment(IDependentController controller, bool silently)
	{
		VectorList<Core> controlledCores = controller.GetAssociatedControlledCores();

		SimulationUnit? referenceUnit = null;
		int coreIndex;
		for (coreIndex = controlledCores.Count() - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = controlledCores.ElementAt(coreIndex);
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

	public void EnsureControllerInSimulation(IDependentController controller)
	{
		VectorList<Core> controlledCores = controller.GetAssociatedControlledCores();
		if (controlledCores.Count() > 0)
		{
			controlledCores.ElementAt(0).SimulationUnitOfCore.EnsureInSimulation();
		}
	}

	public static void AddControllerToCore(IIndependentController controller, Core core)
	{
		core.AddCoreController(controller);
	}

	public static void RemoveControllerFromCore(IIndependentController controller, Core core)
	{
		core.RemoveCoreController(controller);
	}

	public void AnnounceControllerToEnvironment(IDependentController controller)
	{
		VectorList<Core> controlledCores = controller.GetAssociatedControlledCores();

		SimulationUnit? referenceUnit = null;
		bool didFusion = false;
		bool anyCoreAwake = false;

		int coreIndex;
		for (coreIndex = controlledCores.Count() - 1; coreIndex >= 0; coreIndex--)
		{
			Core controlledCore = controlledCores.ElementAt(coreIndex);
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
			referenceUnit.ReviveForSimulation(Environment);
		}
	}
}
