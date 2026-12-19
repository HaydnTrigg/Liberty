using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;
using Liberty.Physics.World;
using Liberty.Platform;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal sealed class PhysicsEnvironment
{
	public const int MovementCheckCount = 10;
	private const int CacheObjectCount = 256;

	public readonly PhysicsWorld World;
	public readonly AnomalyManager AnomalyManager = new();
	public readonly MinDistanceDelegatorRoot CollisionDelegatorRoot = new();
	public readonly StandardGravityController StandardGravityController = new();
	public readonly Cluster RootCluster;
	public readonly SimulationUnitsManager SimulationUnitsManager;
	public readonly TimeManager TimeManager;
	public readonly MinDistanceManager MinDistanceManager;
	public readonly OctreeManager OctreeManager;
	public readonly RangeManager RangeManager;
	public readonly ObjectCacheManager CacheObjectManager;
	private readonly RealObject _staticObject;

	public float InverseDeltaPsiTime { get; private set; }
	public float DeltaPsiTime
	{
		get;
		set
		{
			field = value;
			InverseDeltaPsiTime = 1.0f / value;
		}
	}

	public FloatPoint Gravity;
	public float GravityLength;
	public PhysicsTime CurrentTime;
	public PhysicsTime TimeOfNextPsi;
	public PhysicsTime TimeOfLastPsi;
	public int CurrentTimeCode = 1;
	public int MinDistanceEventTimestampReference;
	public EnvironmentState State = EnvironmentState.AnyTime;
	public readonly float IntegratedEnergyDamp;

	private readonly List<Core> _coreReviveList = new();
	private readonly List<Core> _touchedCores = new(128);
	private readonly List<HullManagerBase> _activeHulls = new(128);
	private int _nextSerialNumber;
	private short _nextMovementCheck = MovementCheckCount;

	internal PhysicsEnvironment(PhysicsWorld world)
	{
		World = world;
		FloatPoint defaultGravity = new FloatPoint(0.0f, 9.83f, 0.0f);
		SetGravity(ref defaultGravity);
		DeltaPsiTime = 1.0f / 66.0f;
		RootCluster = new Cluster(this);
		SimulationUnitsManager = new SimulationUnitsManager();
		TimeManager = new TimeManager();
		MinDistanceManager = new MinDistanceManager(this);
		OctreeManager = new OctreeManager();
		RangeManager = new RangeManager(this);
		CacheObjectManager = new ObjectCacheManager(CacheObjectCount);
		TimeOfNextPsi = DeltaPsiTime;
		IntegratedEnergyDamp = MathF.Exp((float)(Math.Log(0.9f)) * DeltaPsiTime);

		RealObjectTemplate realObjectTemplate = new RealObjectTemplate();
		realObjectTemplate.PhysicallyUnmovable = true;
		TransformMatrix massCenterOverride = default;
		massCenterOverride.SetIdentity();
		massCenterOverride.Translation.SetToZero();
		realObjectTemplate.MassCenterOverride = massCenterOverride;
		FloatPoint position = default;
		FloatQuaternion rotation = default;
		rotation.SetIdentity();
		_staticObject = CreateBall(1.0f, realObjectTemplate, in rotation, in position);
	}

	internal int NextSerialNumber() => _nextSerialNumber++;

	internal bool MustPerformMovementCheck()
	{
		if (--_nextMovementCheck != 0)
		{
			return false;
		}
		_nextMovementCheck = (short)(MovementCheckCount * 3 / 2 + (short)FloatConversion.FloatToInt(PhysicsRandom.NextFloat() * (MovementCheckCount / 2)));
		return true;
	}

	internal void RemoveReviveCore(Core core)
	{
		int index = _coreReviveList.LastIndexOf(core);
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

	private void ReviveCoresPsi()
	{
		for (int coreIndex = _coreReviveList.Count - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = _coreReviveList[coreIndex];
			core.EnsureCoreToBeInSimulation();
			core.IsInReviveList = false;
		}
		_coreReviveList.Clear();
	}

	public void Delete()
	{
		_staticObject.DeleteSilently();
		RootCluster.Delete();
		TimeManager.Delete();
		MinDistanceManager.Delete();
		World.EnvironmentWillBeDeleted();
		CacheObjectManager.Delete();
	}

	public void SetGravity(ref FloatPoint gravity)
	{
		Gravity.Set(in gravity);
		GravityLength = gravity.Length();
		StandardGravityController.SetStandardGravity(ref gravity);
	}

	internal void SetCurrentTime(PhysicsTime time)
	{
		CurrentTimeCode++;
		CurrentTime = time;
	}

	public Polygon CreatePolygon(SurfaceManager surfaceManager, RealObjectTemplate realObjectTemplate, in FloatQuaternion rotation, in FloatPoint position) =>
		new Polygon(RootCluster, surfaceManager, realObjectTemplate, in rotation, in position);

	public Ball CreateBall(float radius, RealObjectTemplate realObjectTemplate, in FloatQuaternion rotation, in FloatPoint position) =>
		new Ball(RootCluster, radius, realObjectTemplate, in rotation, in position);

	internal void SimulatePsi()
	{
		State = EnvironmentState.Psi;
		if (_coreReviveList.Count != 0)
		{
			ReviveCoresPsi();
		}

		SimulationUnitsManager.SimulateUnitsPsi(this, _touchedCores);
		NextPsiSolver.CalculateAllNextPsiMatrices(this, _touchedCores, _activeHulls);

		State = EnvironmentState.PsiHull;
		NextPsiSolver.CommitAllHullManagers(_activeHulls);
		_touchedCores.Clear();
		_activeHulls.Clear();

		State = EnvironmentState.PsiShort;
		MinDistanceManager.RecalculateAllExactMinDistances();

		State = EnvironmentState.PsiCritical;
		MinDistanceManager.RecalculateAllExactMinDistanceEvents();

		State = EnvironmentState.AnyTime;
	}
}
