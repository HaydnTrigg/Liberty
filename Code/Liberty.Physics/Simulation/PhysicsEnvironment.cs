using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;
using Liberty.Platform;

namespace Liberty.Physics.Simulation;

internal class PhysicsEnvironment
{
	public const int ValidMagicNumber = 123456;
	public const int MovementCheckCount = 10;

	internal StandardGravityController _standardGravityController;
	internal TimeManager _timeManager;
	internal SimulationUnitsManager _simulationUnitsManager;
	internal ClusterManager _clusterManager;
	internal MinDistanceManager _minDistanceManager;
	internal OctreeManager _octreeManager;
	internal ICollisionFilter _collisionFilter;
	internal RangeManager _rangeManager;
	internal AnomalyManager _anomalyManager;
	internal AnomalyLimits _anomalyLimits;
	internal RealObject _staticObject;
	internal ControllerManager _controllerManager;
	internal ObjectCacheManager _cacheObjectManager;
	internal MaterialManager _materialManager;

	internal float _deltaPsiTime;
	internal float _inverseDeltaPsiTime;
	internal FloatPoint _gravity;
	internal float _gravityLength;

	internal VectorList<ICollisionListener> _collisionListeners = new VectorList<ICollisionListener>();
	internal VectorList<Core> _coreReviveList = new VectorList<Core>();

	internal EnvironmentManager _environmentManager;

	internal bool MustPerformMovementCheck()
	{
		_nextMovementCheck--;
		if (_nextMovementCheck == 0)
		{
			_nextMovementCheck = (short)(MovementCheckCount * 3 / 2 + (short)FloatConversion.FloatToInt(PhysicsRandom.NextFloat() * (MovementCheckCount / 2)));
			return true;
		}
		else
		{
			return false;
		}
	}

	internal PhysicsTime _currentTime;
	internal int _nextSerialNumber;
	internal int GetNextSerialNumber() { return _nextSerialNumber++; }
	internal PhysicsTime _timeOfNextPsi;
	internal PhysicsTime _timeOfLastPsi;
	internal int _currentTimeCode;
	internal int _minDistanceEventTimestampReference;
	internal short _nextMovementCheck;
	internal EnvironmentState _state;

	internal float _integratedEnergyDamp;
	internal float GetIntegratedEnergyDamp() { return _integratedEnergyDamp; }

	public VectorList<IObjectListener> GlobalObjectListeners = new VectorList<IObjectListener>();
	public VectorList<ICollisionDelegatorRoot> CollisionDelegatorRoots = new VectorList<ICollisionDelegatorRoot>();

	public PhysicsTime GetNextPsiTime() { return _timeOfNextPsi; }
	public PhysicsTime GetOldTimeOfLastPsi() { return _timeOfLastPsi; }
	public float GetDeltaPsiTime() { return _deltaPsiTime; }
	public float GetInverseDeltaPsiTime() { return _inverseDeltaPsiTime; }
	public int GetCurrentTimeCode() { return _currentTimeCode; }
	public EnvironmentState GetEnvironmentState() { return _state; }

	public TimeManager GetTimeManager() { return _timeManager; }
	public ControllerManager GetControllerManager() { return _controllerManager; }
	public MinDistanceManager GetMinDistanceManager() { return _minDistanceManager; }
	public SimulationUnitsManager GetSimulationUnitsManager() { return _simulationUnitsManager; }
	public ObjectCacheManager GetCacheObjectManager() { return _cacheObjectManager; }
	public OctreeManager GetOctreeManager() { return _octreeManager; }

	public RangeManager GetRangeManager() { return _rangeManager; }
	public MaterialManager GetMaterialManager() { return _materialManager; }
	public ICollisionFilter GetCollisionFilter() { return _collisionFilter; }
	public AnomalyManager GetAnomalyManager() { return _anomalyManager; }
	public AnomalyLimits GetAnomalyLimits() { return _anomalyLimits; }

	public PhysicsTime GetCurrentTime() { return _currentTime; }

	public ref readonly FloatPoint GetGravity() { return ref _gravity; }

	public int MagicNumber;

	internal void RemoveReviveCore(Core core)
	{
		int index = _coreReviveList.IndexOf(core);
		if (index >= 0)
		{
			_coreReviveList.RemoveAt(index);
			core.IsInReviveList = false;
		}
	}

	internal void AddReviveCore(Core core)
	{
		if (core.IsInReviveList)
		{
			return;
		}

		_coreReviveList.Add(core);
		core.IsInReviveList = true;
	}

	internal void ReviveCoresPsi()
	{
		for (int coreIndex = _coreReviveList.Count() - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = _coreReviveList.ElementAt(coreIndex);
			core.EnsureCoreToBeInSimulation();
			core.IsInReviveList = false;
		}
		_coreReviveList.Clear();
	}

	internal PhysicsEnvironment(EnvironmentManager manager, ApplicationEnvironment applicationEnvironment)
	{
		_standardGravityController = null;
		_timeManager = null;
		_simulationUnitsManager = null;
		_clusterManager = null;
		_minDistanceManager = null;
		_octreeManager = null;
		_collisionFilter = null;
		_rangeManager = null;
		_anomalyManager = null;
		_anomalyLimits = null;
		_staticObject = null;
		_controllerManager = null;
		_cacheObjectManager = null;
		_materialManager = null;
		_deltaPsiTime = 0.0f;
		_inverseDeltaPsiTime = 0.0f;
		_gravity = default;
		_gravityLength = 0.0f;
		_collisionListeners = new VectorList<ICollisionListener>();
		_coreReviveList = new VectorList<Core>();
		_environmentManager = null;
		_currentTime = default;
		_nextSerialNumber = 0;
		_timeOfNextPsi = default;
		_timeOfLastPsi = default;
		_currentTimeCode = 0;
		_minDistanceEventTimestampReference = 0;
		_nextMovementCheck = 0;
		_state = 0;
		_integratedEnergyDamp = 0.0f;
		GlobalObjectListeners = new VectorList<IObjectListener>();
		CollisionDelegatorRoots = new VectorList<ICollisionDelegatorRoot>();
		MagicNumber = 0;

		_state = EnvironmentState.AnyTime;

		{
			_materialManager = new MaterialManager();

			_collisionFilter = applicationEnvironment.CollisionFilter;
			if (_collisionFilter == null)
			{
				_collisionFilter = new CollisionGroupFilter();
			}

			_anomalyManager = new AnomalyManager();
			_anomalyLimits = new AnomalyLimits();
			CollisionDelegatorRoots.Add(new MinDistanceDelegatorRoot());
		}

		{
			_standardGravityController = new StandardGravityController();
			FloatPoint defaultGravity = new FloatPoint(0.0f, 9.83f, 0.0f);
			SetGravity(ref defaultGravity);
			_standardGravityController.Gravity.Set(in defaultGravity);
			manager.Environments.Add(this);
		}

		_controllerManager = new ControllerManager(this);

		SetDeltaPsiTime(1.0f / 66.0f);
		_clusterManager = new ClusterManager(this);
		_simulationUnitsManager = new SimulationUnitsManager();
		_timeManager = new TimeManager();
		_minDistanceManager = new MinDistanceManager(this);
		_octreeManager = new OctreeManager();

		_rangeManager = new RangeManager(this);

		_cacheObjectManager = new ObjectCacheManager(applicationEnvironment.CacheObjectCount);

		_environmentManager = manager;
		_currentTimeCode = 1;
		_currentTime = 0.0f;
		_timeOfNextPsi = GetDeltaPsiTime();

		_nextMovementCheck = MovementCheckCount;

		_integratedEnergyDamp = MathF.Exp((float)(Math.Log(0.9f)) * GetDeltaPsiTime());

		MinDistanceMinimizer.InitializeMinimizeFunctionTable();
		MinDistanceEventSolver.InitializeEventFunctionTable();

		{
			BallTemplate ballTemplate = new BallTemplate();
			ballTemplate.Radius = 1.0f;
			RealObjectTemplate realObjectTemplate = new RealObjectTemplate();
			realObjectTemplate.PhysicallyUnmovable = true;
			TransformMatrix massCenterOverride = default;
			massCenterOverride.SetIdentity();
			massCenterOverride.Translation.SetToZero();
			realObjectTemplate.MassCenterOverride = massCenterOverride;

			FloatPoint position = default; position.SetToZero();
			FloatQuaternion rotation = default; rotation.SetIdentity();
			_staticObject = this.CreateBall(ballTemplate, realObjectTemplate, in rotation, in position);
		}

		MagicNumber = ValidMagicNumber;
	}

	public void SetDeltaPsiTime(float deltaPsiTime)
	{
		_deltaPsiTime = deltaPsiTime;
		_inverseDeltaPsiTime = 1.0f / _deltaPsiTime;
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		if (MagicNumber != ValidMagicNumber)
		{
			return;
		}

		_staticObject.DeleteSilently();
		_staticObject = null;
		_clusterManager.Delete(); _clusterManager = null;

		_standardGravityController = null;
		_controllerManager = null;
		_timeManager.Delete(); _timeManager = null;
		_simulationUnitsManager = null;
		_minDistanceManager.Delete(); _minDistanceManager = null;
		_octreeManager = null;

		_collisionFilter.EnvironmentWillBeDeleted();
		_collisionFilter = null;

		_anomalyManager.EnvironmentWillBeDeleted();
		_anomalyManager = null;

		_anomalyLimits.EnvironmentWillBeDeleted();
		_anomalyLimits = null;

		_materialManager.EnvironmentWillBeDeleted();
		_materialManager = null;

		_rangeManager.EnvironmentWillBeDeleted();
		_rangeManager = null;

		for (int rootIndex = CollisionDelegatorRoots.Count() - 1; rootIndex >= 0; rootIndex--)
		{
			ICollisionDelegatorRoot delegatorRoot = CollisionDelegatorRoots.ElementAt(rootIndex);
			delegatorRoot.EnvironmentIsGoingToBeDeletedEvent();
		}
		CollisionDelegatorRoots.Clear();

		_cacheObjectManager.Delete(); _cacheObjectManager = null;

		_environmentManager.Environments.Remove(this);
	}

	public void FireObjectIsRemovedFromCollisionDetection(RealObject realObject)
	{
		for (int rootIndex = CollisionDelegatorRoots.Count() - 1; rootIndex >= 0; rootIndex--)
		{
			ICollisionDelegatorRoot delegatorRoot = CollisionDelegatorRoots.ElementAt(rootIndex);
			delegatorRoot.ObjectIsRemovedFromCollisionDetection(realObject);
		}
	}

	public void SetGravity(ref FloatPoint gravity)
	{
		_gravity.Set(in gravity);
		_gravityLength = gravity.Length();
		_standardGravityController.SetStandardGravity(ref gravity);
	}

	public Cluster GetRootCluster()
	{
		return _clusterManager.GetRootCluster();
	}

	public void SimulateVariableTimeStep(float deltaTime)
	{
		_timeManager.SimulateVariableTimeStep(this, deltaTime);
	}

	internal void SetCurrentTime(PhysicsTime time)
	{
		_currentTimeCode++;
		_currentTime = time;
	}

	public Polygon CreatePolygon(SurfaceManager surfaceManager, RealObjectTemplate realObjectTemplate, in FloatQuaternion rotation, in FloatPoint position)
	{
		return new Polygon(GetRootCluster(), surfaceManager, realObjectTemplate, in rotation, in position);
	}

	public Ball CreateBall(BallTemplate ballTemplate, RealObjectTemplate realObjectTemplate, in FloatQuaternion rotation, in FloatPoint position)
	{
		return new Ball(GetRootCluster(), ballTemplate, realObjectTemplate, in rotation, in position);
	}

	public void AddGlobalObjectListener(IObjectListener listener)
	{
		this.GlobalObjectListeners.Add(listener);
	}

	public void FireEventObjectDeleted(ObjectEvent objectEvent)
	{
		int listenerIndex;
		for (listenerIndex = this.GlobalObjectListeners.Count() - 1; listenerIndex >= 0; listenerIndex--)
		{
			IObjectListener listener = this.GlobalObjectListeners.ElementAt(listenerIndex);
			listener.EventObjectDeleted(objectEvent);
		}
	}

	public void FireEventObjectFrozen(ObjectEvent objectEvent)
	{
		int listenerIndex;
		for (listenerIndex = this.GlobalObjectListeners.Count() - 1; listenerIndex >= 0; listenerIndex--)
		{
			IObjectListener listener = this.GlobalObjectListeners.ElementAt(listenerIndex);
			listener.EventObjectFrozen(objectEvent);
		}
	}

	public void FireEventObjectRevived(ObjectEvent objectEvent)
	{
		int listenerIndex;
		for (listenerIndex = this.GlobalObjectListeners.Count() - 1; listenerIndex >= 0; listenerIndex--)
		{
			IObjectListener listener = this.GlobalObjectListeners.ElementAt(listenerIndex);
			listener.EventObjectRevived(objectEvent);
		}
	}

	internal void FireEventPostCollision(CollisionEvent collisionEvent)
	{
		int listenerIndex;
		for (listenerIndex = _collisionListeners.Count() - 1; listenerIndex >= 0; listenerIndex--)
		{
			ICollisionListener listener = _collisionListeners.ElementAt(listenerIndex);
			listener.EventPostCollision(collisionEvent);
		}
	}

	public void AddGlobalCollisionListener(ICollisionListener listener)
	{
		_collisionListeners.Add(listener);
	}

	internal void SimulatePsi()
	{
		_state = EnvironmentState.Psi;
		if (_coreReviveList.Count() != 0)
		{
			ReviveCoresPsi();
		}

		CoreList128 touchedCores = new CoreList128();
		GetSimulationUnitsManager().SimulateUnitsPsi(this, touchedCores);

		HullList128 activeHulls = new HullList128();
		NextPsiSolver.CalculateAllNextPsiMatrices(this, touchedCores, activeHulls);

		_state = EnvironmentState.PsiHull;
		NextPsiSolver.CommitAllHullManagers(activeHulls);

		_state = EnvironmentState.PsiShort;
		GetMinDistanceManager().RecalculateAllExactMinDistances();

		_state = EnvironmentState.PsiCritical;
		GetMinDistanceManager().RecalculateAllExactMinDistanceEvents();

		_state = EnvironmentState.AnyTime;
		return;
	}
}
