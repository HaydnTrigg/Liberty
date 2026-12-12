using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class SimulationUnit
{
	private MovementType _movementType;

	public bool UnionFindNeeded;
	public bool HasFastObjects;
	public bool JustSlowedDown;

	public SimulationUnit PreviousUnit;
	public SimulationUnit NextUnit;

	public CoreList2 Cores = new CoreList2();
	public VectorList<SimulationUnitControllerCoreList> ControllerCores = new VectorList<SimulationUnitControllerCoreList>();

	public void EnsureInSimulation()
	{
		if (_movementType >= MovementType.NotSimulated)
		{
			this.ReviveForSimulation(Cores.ElementAt(0).Environment);
		}
		else
		{
			EnsureCoresMovement();
		}
	}

	public MovementType GetUnitMovementType() { return (MovementType)_movementType; }
	public void SetUnitMovementType(MovementType movementType) { _movementType = movementType; }

	public void CalculateRedundants()
	{
		for (int coreIndex = Cores.Count() - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = Cores.ElementAt(coreIndex);

			for (int controllerIndex = core.ControllersOfCore.Count() - 1; controllerIndex >= 0; controllerIndex--)
			{
				IController controller = core.ControllersOfCore.ElementAt(controllerIndex);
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
		for (controllerIndex = ControllerCores.Count() - 1; controllerIndex >= 0; controllerIndex--)
		{
			if (ControllerCores.ElementAt(controllerIndex).Controller == controller)
			{
				return true;
			}
		}
		return false;
	}

	public void AddControlledCoreForController(IController controller, Core core)
	{
		int controllerIndex;
		for (controllerIndex = ControllerCores.Count() - 1; controllerIndex >= 0; controllerIndex--)
		{
			if (ControllerCores.ElementAt(controllerIndex).Controller == controller)
			{
				break;
			}
		}
		ControllerCores.ElementAt(controllerIndex).CoresControlledBy.Add(core);
	}

	public void AddController(IController newController)
	{
		SimulationUnitControllerCoreList controllerCoreList = new SimulationUnitControllerCoreList();
		controllerCoreList.Controller = newController;
		ControllerCores.Add(controllerCoreList);
	}

	public void Split(Core splitRoot)
	{
		Core core;
		Core nextSplitRoot = null;
		bool nextSplitNecessary = false;
		SimulationUnit newUnit = new SimulationUnit();
		newUnit._movementType = MovementType.Moving;
		SimulationUnitsManager unitsManager;
		unitsManager = splitRoot.Environment.GetSimulationUnitsManager();
		unitsManager.AddUnitToManager(newUnit);

		int coreIndex;
		for (coreIndex = 0; coreIndex < Cores.Count(); coreIndex++)
		{
			core = Cores.ElementAt(coreIndex);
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
			this.Split(nextSplitRoot);
		}
	}

	public void PerformTestAndSplit()
	{
		Core splitRoot = FindSecondSystemRoot();
		if (splitRoot != null)
		{
			this.ClearRedundants();
			Split(splitRoot);
			this.CalculateRedundants();
		}
	}

	public Core FindSecondSystemRoot()
	{
		Core core;
		for (int coreIndex = Cores.Count() - 1; coreIndex >= 0; coreIndex--)
		{
			core = Cores.ElementAt(coreIndex);
			core.UnionFindParent = null;
		}

		for (int controllerIndex = ControllerCores.Count() - 1; controllerIndex >= 0; controllerIndex--)
		{
			IController controller = ControllerCores.ElementAt(controllerIndex).Controller;
			VectorList<Core> controlledCores;
			controlledCores = controller.GetAssociatedControlledCores();
			int coreIndex;
			coreIndex = controlledCores.Count() - 1;
			if (coreIndex >= 0)
			{
				Core root = controlledCores.ElementAt(0).UnionFindGetFather();
				for (; coreIndex >= 0; coreIndex--)
				{
					Core controlledCore = controlledCores.ElementAt(coreIndex);
					Core coreRoot = controlledCore.UnionFindGetFather();
					if (root != coreRoot)
					{
						coreRoot.UnionFindParent = root;
					}
				}
			}
		}

		Core firstRoot = this.Cores.ElementAt(0).UnionFindGetFather();

		{
			int coreIndex;
			for (coreIndex = 0; coreIndex < Cores.Count(); coreIndex++)
			{
				Core unitCore = Cores.ElementAt(coreIndex);
				Core coreRoot = unitCore.UnionFindGetFather();
				if (coreRoot != firstRoot)
				{
					return coreRoot;
				}
			}
		}
		return null;
	}

	public void ClearRedundants()
	{
		ControllerCores.Clear();
	}

	public void AbsorbCores(SimulationUnit secondUnit)
	{
		PhysicsEnvironment environment = null;
		int coreIndex;
		for (coreIndex = 0; coreIndex < secondUnit.Cores.Count(); coreIndex++)
		{
			Core core = secondUnit.Cores.ElementAt(coreIndex);
			this.AddCore(core);
			environment = core.Environment;
			core.SimulationUnitOfCore = this;
		}

		environment.GetSimulationUnitsManager().RemoveUnitFromManager(secondUnit);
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
		for (controllerIndex = ControllerCores.Count() - 1; controllerIndex >= 0; controllerIndex--)
		{
			if (ControllerCores.ElementAt(controllerIndex).Controller == controller)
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
		for (coreControllerIndex = removedCore.ControllersOfCore.Count() - 1; coreControllerIndex >= 0; coreControllerIndex--)
		{
			IController controller = removedCore.ControllersOfCore.ElementAt(coreControllerIndex);
			int controllerIndex = GetControllerIndex(controller);
			SimulationUnitControllerCoreList controllerCoreList = ControllerCores.ElementAt(controllerIndex);
			controllerCoreList.CoresControlledBy.Remove(removedCore);
			if (controllerCoreList.CoresControlledBy.Count() == 0)
			{
				RemoveController(controller);
			}
		}
		if (Cores.Count() == 0)
		{
			removedCore.Environment.GetSimulationUnitsManager().RemoveUnitFromManager(this);
			this.Delete();
		}
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		this.ClearRedundants();
	}

	public SimulationUnit()
	{
		UnionFindNeeded = false;
		_movementType = MovementType.NotSimulated;
		JustSlowedDown = false;
		HasFastObjects = false;
	}

	public void RemoveController(IController controller)
	{
		int controllerIndex = GetControllerIndex(controller);

		ControllerCores.RemoveAt(controllerIndex);
	}

	public void AddCore(Core core)
	{
		Cores.Add(core);
	}

	public void RemoveCoreFromList(Core core)
	{
		Cores.Remove(core);
	}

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
		SimulationUnitControllerCoreList controllerCoreList = ControllerCores.ElementAt(controllerIndex);
		controllerCoreList.CoresControlledBy.Remove(core);
		if (controllerCoreList.CoresControlledBy.Count() <= 0)
		{
			ControllerCores.RemoveAt(controllerIndex);
		}
	}

	public void SortControllers()
	{
		int controllerCount = ControllerCores.Count();

		int firstIndex = 0;
		while (true)
		{
			int secondIndex = firstIndex + 1;
			if (secondIndex >= controllerCount)
			{
				break;
			}
			ControllerPriority secondPriority = ControllerCores.ElementAt(secondIndex).Controller.GetControllerPriority();
			if (ControllerCores.ElementAt(firstIndex).Controller.GetControllerPriority() > secondPriority)
			{
				SwapControllers(firstIndex, secondIndex);
				int insertIndex = firstIndex;
				while ((insertIndex > 0) && (ControllerCores.ElementAt(insertIndex - 1).Controller.GetControllerPriority() > secondPriority))
				{
					SwapControllers(insertIndex - 1, insertIndex);
					insertIndex--;
				}
			}
			firstIndex = secondIndex;
		}
	}

	public void SwapControllers(int firstIndex, int secondIndex)
	{
		ControllerCores.SwapElements(firstIndex, secondIndex);
	}

	public void ReviveForSimulation(PhysicsEnvironment environment)
	{
		bool reviveAllCores;
		do
		{
			reviveAllCores = false;
			for (int coreIndex = Cores.Count() - 1; coreIndex >= 0; coreIndex--)
			{
				Core core = Cores.ElementAt(coreIndex);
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

		if (_movementType == MovementType.NotSimulated)
		{
			environment.GetSimulationUnitsManager().RemoveUnitFromManager(this);
			_movementType = MovementType.Moving;
			environment.GetSimulationUnitsManager().AddUnitToManager(this);
		}
	}

	public void EnsureCoresMovement()
	{
		Core core;
		int coreIndex;
		for (coreIndex = Cores.Count() - 1; coreIndex >= 0; coreIndex--)
		{
			core = Cores.ElementAt(coreIndex);
			core.ResetFreezeCheckValues();
		}
	}

	public void ClearMovementCheckValues()
	{
		for (int coreIndex = Cores.Count() - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = Cores.ElementAt(coreIndex);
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
		MovementType unitMovementState = MovementType.Calm;
		PhysicsTime currentTime = environment.GetCurrentTime();
		for (int coreIndex = Cores.Count() - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = Cores.ElementAt(coreIndex);
			core.MovementState = core.CalculateMovementState(currentTime);
			unitMovementState = (MovementType)((int)unitMovementState & (int)core.MovementState);
		}
		if (unitMovementState == MovementType.Calm)
		{
			for (int coreIndex = Cores.Count() - 1; coreIndex >= 0; coreIndex--)
			{
				Core core = Cores.ElementAt(coreIndex);
				core.FreezeSimulationCore();
			}
			environment.GetSimulationUnitsManager().RemoveUnitFromManager(this);
			_movementType = MovementType.NotSimulated;
			environment.GetSimulationUnitsManager().AddUnitToManager(this);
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

	public void SimulatePsi(SimulationEvent simulationEvent, VectorList<Core> touchedCores)
	{
		simulationEvent.SimulatedUnit = this;
		int controllerCount = ControllerCores.Count();

		PhysicsTime currentTime = simulationEvent.Environment.GetCurrentTime();

		bool fastMovingFlag = false;

		float fastMovingMargin;

		for (int coreIndex = Cores.Count() - 1; coreIndex >= 1; coreIndex--)
		{
			Core core = Cores.ElementAt(coreIndex);
			this.InitializeMovingCoreForPsi(core, in currentTime);

			core.CommitAllAsyncPushes();
			fastMovingMargin = Core.ObjectMovingFastSpeed * Core.ObjectMovingFastSpeed - core.Speed.SquaredLength();
			core.TemporarilyUnmovable = false;
			core.ImpactsSinceLastPsi = 0;
			fastMovingFlag |= float.IsNegative(fastMovingMargin);
		}

		{
			Core core = Cores.ElementAt(0);
			this.InitializeMovingCoreForPsi(core, in currentTime);
			core.CommitAllAsyncPushes();
			fastMovingMargin = Core.ObjectMovingFastSpeed * Core.ObjectMovingFastSpeed - core.Speed.SquaredLength();
			core.TemporarilyUnmovable = false;
			core.ImpactsSinceLastPsi = 0;
			fastMovingFlag |= float.IsNegative(fastMovingMargin);
		}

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
			IController controller = ControllerCores.ElementAt(controllerIndex).Controller;
			controller.DoSimulationController(simulationEvent, ControllerCores.ElementAt(controllerIndex).CoresControlledBy);
		}

		for (int coreIndex = Cores.Count() - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = Cores.ElementAt(coreIndex);
			core.CalculateNextPsiMatrix(touchedCores);
		}

		if (checkMovementState)
		{
			this.CalculateMovementState(simulationEvent.Environment);
		}

		for (int coreIndex = Cores.Count() - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = Cores.ElementAt(coreIndex);
			for (int objectIndex = core.Objects.Count() - 1; objectIndex >= 0; objectIndex--)
			{
				RealObject realObject = core.Objects.ElementAt(objectIndex);
				realObject.RecalculateInvalidMinDistancesOfObject();
			}
		}

		if (UnionFindNeeded)
		{
			DoUnionFind();
		}
	}
}
