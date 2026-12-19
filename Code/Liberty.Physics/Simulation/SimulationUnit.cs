using System.Diagnostics;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal class SimulationUnit
{
	public MovementType MovementType;

	public bool UnionFindNeeded;
	public bool HasFastObjects;
	public bool JustSlowedDown;

	public SimulationUnit? PreviousUnit;
	public SimulationUnit? NextUnit;

	public List<Core> Cores = new(2);
	public List<SimulationUnitControllerCoreList> ControllerCores = new List<SimulationUnitControllerCoreList>();

	public void EnsureInSimulation()
	{
		if (MovementType >= MovementType.NotSimulated)
		{
			this.ReviveForSimulation(Cores[0].Environment);
		}
		else
		{
			EnsureCoresMovement();
		}
	}

	public void CalculateRedundants()
	{
		for (int coreIndex = Cores.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = Cores[coreIndex];

			for (int controllerIndex = core.ControllersOfCore.Count - 1; controllerIndex >= 0; controllerIndex--)
			{
				IController controller = core.ControllersOfCore[controllerIndex];
				if (!this.IsControllerKnown(controller))
				{
					this.AddController(controller);
				}
				this.AddControlledCoreForController(controller, core);
			}
		}
		SortControllers();
	}

	public bool IsControllerKnown(IController controller)
	{
		int controllerIndex;
		for (controllerIndex = ControllerCores.Count - 1; controllerIndex >= 0; controllerIndex--)
		{
			if (ControllerCores[controllerIndex].Controller == controller)
			{
				return true;
			}
		}
		return false;
	}

	public void AddControlledCoreForController(IController controller, Core core)
	{
		int controllerIndex;
		for (controllerIndex = ControllerCores.Count - 1; controllerIndex >= 0; controllerIndex--)
		{
			if (ControllerCores[controllerIndex].Controller == controller)
			{
				break;
			}
		}
		ControllerCores[controllerIndex].CoresControlledBy.Add(core);
	}

	public void AddController(IController newController)
	{
		SimulationUnitControllerCoreList controllerCoreList = new SimulationUnitControllerCoreList { Controller = newController };
		ControllerCores.Add(controllerCoreList);
	}

	public void Split(Core splitRoot)
	{
		Core core;
		Core? nextSplitRoot = null;
		bool nextSplitNecessary = false;
		SimulationUnit newUnit = new SimulationUnit();
		newUnit.MovementType = MovementType.Moving;
		SimulationUnitsManager unitsManager;
		unitsManager = splitRoot.Environment.SimulationUnitsManager;
		unitsManager.AddUnitToManager(newUnit);

		int coreIndex;
		for (coreIndex = 0; coreIndex < Cores.Count; coreIndex++)
		{
			core = Cores[coreIndex];
			Core coreRoot = core.UnionFindGetFather();
			if (coreRoot != splitRoot)
			{
				if (nextSplitRoot != null)
				{
					if (coreRoot != nextSplitRoot)
					{
						nextSplitNecessary = true;
					}
				}
				else
				{
					nextSplitRoot = coreRoot;
				}
			}
			else
			{
				Cores.RemoveAt(coreIndex);
				coreIndex--;
				newUnit.Cores.Add(core);
				core.SimulationUnitOfCore = newUnit;
			}
		}

		newUnit.CalculateRedundants();
		if (nextSplitNecessary)
		{
			Debug.Assert(nextSplitRoot != null);
			this.Split(nextSplitRoot);
		}
	}

	public void PerformTestAndSplit()
	{
		Core? splitRoot = FindSecondSystemRoot();
		if (splitRoot != null)
		{
			this.ClearRedundants();
			Split(splitRoot);
			this.CalculateRedundants();
		}
	}

	public Core? FindSecondSystemRoot()
	{
		for (int coreIndex = Cores.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Cores[coreIndex].UnionFindParent = null;
		}

		for (int controllerIndex = ControllerCores.Count - 1; controllerIndex >= 0; controllerIndex--)
		{
			IController controller = ControllerCores[controllerIndex].Controller;
			List<Core> controlledCores;
			controlledCores = controller.GetAssociatedControlledCores();
			int coreIndex = controlledCores.Count - 1;
			if (coreIndex >= 0)
			{
				Core root = controlledCores[0].UnionFindGetFather();
				for (; coreIndex >= 0; coreIndex--)
				{
					Core controlledCore = controlledCores[coreIndex];
					Core coreRoot = controlledCore.UnionFindGetFather();
					if (root != coreRoot)
					{
						coreRoot.UnionFindParent = root;
					}
				}
			}
		}

		Core firstRoot = this.Cores[0].UnionFindGetFather();

		for (int coreIndex = 0; coreIndex < Cores.Count; coreIndex++)
		{
			Core unitCore = Cores[coreIndex];
			Core coreRoot = unitCore.UnionFindGetFather();
			if (coreRoot != firstRoot)
			{
				return coreRoot;
			}
		}
		return null;
	}

	public void ClearRedundants() => ControllerCores.Clear();

	public void AbsorbCores(SimulationUnit secondUnit)
	{
		PhysicsEnvironment? environment = null;
		int coreIndex;
		for (coreIndex = 0; coreIndex < secondUnit.Cores.Count; coreIndex++)
		{
			Core core = secondUnit.Cores[coreIndex];
			this.AddCore(core);
			environment = core.Environment;
			core.SimulationUnitOfCore = this;
		}

		Debug.Assert(environment != null);
		environment.SimulationUnitsManager.RemoveUnitFromManager(secondUnit);
	}

	public void FuseWith(SimulationUnit secondUnit)
	{
		this.ClearRedundants();

		AbsorbCores(secondUnit);

		this.CalculateRedundants();
	}

	public int GetControllerIndex(IController controller)
	{
		int controllerIndex;
		for (controllerIndex = ControllerCores.Count - 1; controllerIndex >= 0; controllerIndex--)
		{
			if (ControllerCores[controllerIndex].Controller == controller)
			{
				break;
			}
		}
		return controllerIndex;
	}

	public void RemoveCore(Core removedCore)
	{
		RemoveCoreFromList(removedCore);
		int coreControllerIndex;
		for (coreControllerIndex = removedCore.ControllersOfCore.Count - 1; coreControllerIndex >= 0; coreControllerIndex--)
		{
			IController controller = removedCore.ControllersOfCore[coreControllerIndex];
			int controllerIndex = GetControllerIndex(controller);
			SimulationUnitControllerCoreList controllerCoreList = ControllerCores[controllerIndex];
			controllerCoreList.CoresControlledBy.RemoveLast(removedCore);
			if (controllerCoreList.CoresControlledBy.Count == 0)
			{
				RemoveController(controller);
			}
		}
		if (Cores.Count == 0)
		{
			removedCore.Environment.SimulationUnitsManager.RemoveUnitFromManager(this);
			this.Delete();
		}
	}

	public void Delete() => this.ClearRedundants();

	public SimulationUnit()
	{
		UnionFindNeeded = false;
		MovementType = MovementType.NotSimulated;
		JustSlowedDown = false;
		HasFastObjects = false;
	}

	public void RemoveController(IController controller)
	{
		int controllerIndex = GetControllerIndex(controller);

		ControllerCores.RemoveAt(controllerIndex);
	}

	public void AddCore(Core core) => Cores.Add(core);

	public void RemoveCoreFromList(Core core) => Cores.RemoveLast(core);

	public void AddControllerOfCore(Core core, IController controller)
	{
		if (!IsControllerKnown(controller))
		{
			AddController(controller);
		}
		AddControlledCoreForController(controller, core);
		this.SortControllers();
	}

	public void RemoveControllerOfCore(Core core, IController controller)
	{
		int controllerIndex = GetControllerIndex(controller);
		SimulationUnitControllerCoreList controllerCoreList = ControllerCores[controllerIndex];
		controllerCoreList.CoresControlledBy.RemoveLast(core);
		if (controllerCoreList.CoresControlledBy.Count <= 0)
		{
			ControllerCores.RemoveAt(controllerIndex);
		}
	}

	public void SortControllers()
	{
		int controllerCount = ControllerCores.Count;

		int firstIndex = 0;
		while (true)
		{
			int secondIndex = firstIndex + 1;
			if (secondIndex >= controllerCount)
			{
				break;
			}
			ControllerPriority secondPriority = ControllerCores[secondIndex].Controller.GetControllerPriority();
			if (ControllerCores[firstIndex].Controller.GetControllerPriority() > secondPriority)
			{
				SwapControllers(firstIndex, secondIndex);
				int insertIndex = firstIndex;
				while ((insertIndex > 0) && (ControllerCores[insertIndex - 1].Controller.GetControllerPriority() > secondPriority))
				{
					SwapControllers(insertIndex - 1, insertIndex);
					insertIndex--;
				}
			}
			firstIndex = secondIndex;
		}
	}

	public void SwapControllers(int firstIndex, int secondIndex) => ControllerCores.SwapElements(firstIndex, secondIndex);

	public void ReviveForSimulation(PhysicsEnvironment environment)
	{
		bool reviveAllCores;
		do
		{
			reviveAllCores = false;
			for (int coreIndex = Cores.Count - 1; coreIndex >= 0; coreIndex--)
			{
				Core core = Cores[coreIndex];
				if (core.MovementState >= MovementType.NotSimulated)
				{
					bool frictionSystemWasGrown;
					frictionSystemWasGrown = core.ReviveSimulationCore();
					if (frictionSystemWasGrown)
					{
						reviveAllCores = true;
						break;
					}
				}
			}
		} while (reviveAllCores);

		if (MovementType == MovementType.NotSimulated)
		{
			environment.SimulationUnitsManager.RemoveUnitFromManager(this);
			MovementType = MovementType.Moving;
			environment.SimulationUnitsManager.AddUnitToManager(this);
		}
	}

	public void EnsureCoresMovement()
	{
		Core core;
		int coreIndex;
		for (coreIndex = Cores.Count - 1; coreIndex >= 0; coreIndex--)
		{
			core = Cores[coreIndex];
			core.ResetFreezeCheckValues();
		}
	}

	public void ClearMovementCheckValues()
	{
		for (int coreIndex = Cores.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = Cores[coreIndex];
			core.ResetFreezeCheckValues();
		}
	}

	public void DoUnionFind()
	{
		this.ClearRedundants();
		this.CalculateRedundants();
		this.PerformTestAndSplit();
		this.UnionFindNeeded = false;
	}

	public bool CalculateMovementState(PhysicsEnvironment environment)
	{
		bool allCalm = true;
		PhysicsTime currentTime = environment.CurrentTime;
		for (int coreIndex = Cores.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = Cores[coreIndex];
			core.MovementState = core.CalculateMovementState(currentTime);
			allCalm &= core.MovementState == MovementType.Calm;
		}
		if (allCalm)
		{
			for (int coreIndex = Cores.Count - 1; coreIndex >= 0; coreIndex--)
			{
				Core core = Cores[coreIndex];
				core.FreezeSimulationCore();
			}
			environment.SimulationUnitsManager.RemoveUnitFromManager(this);
			MovementType = MovementType.NotSimulated;
			environment.SimulationUnitsManager.AddUnitToManager(this);
			return true;
		}
		return false;
	}

	private void InitializeMovingCoreForPsi(Core core, in PhysicsTime currentTime)
	{
		float timeSinceLastPsi = currentTime - core.TimeOfLastPsi;

		core.RotationWorldFromCoreNextPsi.GetRotationMatrix(ref core.WorldFromCoreLastPsi);
		core.WorldFromCoreLastPsi.Translation.AddMultiple(in core.PositionWorldFromCoreLastPsi, in core.DeltaWorldFromCorePsis, timeSinceLastPsi);
	}

	public void SimulatePsi(SimulationEvent simulationEvent, List<Core> touchedCores)
	{
		simulationEvent.SimulatedUnit = this;
		int controllerCount = ControllerCores.Count;

		PhysicsTime currentTime = simulationEvent.Environment.CurrentTime;

		bool fastMovingFlag = false;

		float fastMovingMargin;

		for (int coreIndex = Cores.Count - 1; coreIndex >= 1; coreIndex--)
		{
			Core core = Cores[coreIndex];
			this.InitializeMovingCoreForPsi(core, in currentTime);

			core.CommitAllAsyncPushes();
			fastMovingMargin = Core.ObjectMovingFastSpeed * Core.ObjectMovingFastSpeed - core.Speed.SquaredLength();
			core.TemporarilyUnmovable = false;
			fastMovingFlag |= float.IsNegative(fastMovingMargin);
		}

		Core firstCore = Cores[0];
		this.InitializeMovingCoreForPsi(firstCore, in currentTime);
		firstCore.CommitAllAsyncPushes();
		fastMovingMargin = Core.ObjectMovingFastSpeed * Core.ObjectMovingFastSpeed - firstCore.Speed.SquaredLength();
		firstCore.TemporarilyUnmovable = false;
		fastMovingFlag |= float.IsNegative(fastMovingMargin);

		bool checkMovementState;
		if (fastMovingFlag)
		{
			this.HasFastObjects = true;
			checkMovementState = simulationEvent.Environment.MustPerformMovementCheck();
		}
		else
		{
			this.JustSlowedDown = this.HasFastObjects;
			if (JustSlowedDown)
			{
				this.ClearMovementCheckValues();
			}
			HasFastObjects = false;
			checkMovementState = simulationEvent.Environment.MustPerformMovementCheck();
		}

		for (int controllerIndex = controllerCount - 1; controllerIndex >= 0; controllerIndex--)
		{
			IController controller = ControllerCores[controllerIndex].Controller;
			controller.DoSimulationController(simulationEvent, ControllerCores[controllerIndex].CoresControlledBy);
		}

		for (int coreIndex = Cores.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = Cores[coreIndex];
			core.CalculateNextPsiMatrix(touchedCores);
		}

		if (checkMovementState)
		{
			this.CalculateMovementState(simulationEvent.Environment);
		}

		for (int coreIndex = Cores.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = Cores[coreIndex];
			for (int objectIndex = core.Objects.Count - 1; objectIndex >= 0; objectIndex--)
			{
				RealObject realObject = core.Objects[objectIndex];
				realObject.RecalculateInvalidMinDistancesOfObject();
			}
		}

		if (UnionFindNeeded)
		{
			DoUnionFind();
		}
	}
}
