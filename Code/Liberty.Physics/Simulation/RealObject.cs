using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class RealObject : RealObjectFast, ISerialNumbered
{
	public ObjectCache GetCacheObject()
	{
		if (_cacheObject == null)
		{
			PhysicsEnvironment environment = GetEnvironment();
			_cacheObject = environment.GetCacheObjectManager().GetCacheObject(this);
		}
		_cacheObject._referenceCount++;
		if (this.Flags.ObjectMovementState.IsSimulated())
		{
			PhysicsEnvironment environment = GetEnvironment();
			if (environment.GetCurrentTimeCode() > _cacheObject._validUntilTimeCode)
			{
				_cacheObject.UpdateCacheObject();
			}
		}
		return _cacheObject;
	}

	public ObjectCache GetCacheObjectNoLock()
	{
		if (_cacheObject == null)
		{
			PhysicsEnvironment environment = GetEnvironment();
			_cacheObject = environment.GetCacheObjectManager().GetCacheObject(this);
		}
		if (this.Flags.ObjectMovementState.IsSimulated())
		{
			PhysicsEnvironment environment = GetEnvironment();
			if (environment.GetCurrentTimeCode() > _cacheObject._validUntilTimeCode)
			{
				_cacheObject.UpdateCacheObject();
			}
		}
		return _cacheObject;
	}

	public const int NoCollisionGroupStringLength = 8;

	internal SurfaceManager _surfaceManager;

	public int SerialNumber;
	int ISerialNumbered.SerialNumber => SerialNumber;

	public string NoCollisionGroupIdentifier = "";
	private Material? _defaultMaterial;

	public Material DefaultMaterial
	{
		get => _defaultMaterial ?? throw new InvalidOperationException("The object has no material.");
		set => _defaultMaterial = value;
	}
	public OctreeElement? OctreeEntry;
	public float ExtraRadius;

	public Core PhysicalCore;
	public Core FrictionCore;
	public Core OriginalCore;

	public RealSynapse? GetFirstExactSynapse() { return _exactSynapses; }
	public FrictionSynapse? GetFirstFrictionSynapse() { return _frictionSynapses; }
	public HullManager GetHullManager() { return (HullManager)_hullManager; }

	public SurfaceManager GetSurfaceManager() { return _surfaceManager; }
	public OctreeElement RequiredOctreeEntry => OctreeEntry ?? throw new InvalidOperationException("The object is not in collision detection.");

	public void SetMovementState(MovementType movementState) { Flags.ObjectMovementState = movementState; }
	public float GetExtraRadius() { return ExtraRadius; }

	public World.IPhysicsObjectUser? ClientData;

	public Core GetCore() { return PhysicalCore; }
	public MovementType GetMovementState() { return Flags.ObjectMovementState; }

	public bool IsCollisionDetectionEnabled()
	{
		return Flags.CollisionDetectionEnabled;
	}

	public PhantomController? GetControllerPhantom() { return _controllerPhantom; }

	public void ChangeMass(float newMass)
	{
		this.GetCore().SetMass(newMass);
	}

	public void EnableCollisionDetection(bool enable)
	{
		if (enable)
		{
			if (!this.Flags.CollisionDetectionEnabled)
			{
				GetEnvironment().GetMinDistanceManager().EnableCollisionDetectionForObject(this);
				this.Flags.CollisionDetectionEnabled = true;
			}
		}
		else
		{
			if (this.Flags.CollisionDetectionEnabled)
			{
				this.OctreeEntry?.Delete(); this.OctreeEntry = null;
				this.Flags.CollisionDetectionEnabled = false;
				UnlinkContactPoints(true);
			}
		}
	}

	public void EnsureInSimulationNow()
	{
		if (this.PhysicalCore.MovementState == MovementType.NotSimulated)
		{
			this.ReviveObjectForSimulation();
		}
	}

	public virtual void SetNewObjectFromCore(in TransformMatrix objectFromCore)
	{
		TransformMatrix coreFromObject = default; coreFromObject.SetOrthonormalInverse(in objectFromCore);
		if (coreFromObject.Translation.SquaredLength() < NumericLimits.WorldResolution * NumericLimits.WorldResolution)
		{
			Flags.ShiftCoreFromObjectIsZero = true;
			_shiftCoreFromObject.SetToZero();
		}
		else
		{
			_shiftCoreFromObject.Set(in coreFromObject.Translation);
			Flags.ShiftCoreFromObjectIsZero = false;
		}
		ref readonly TransformMatrix transform = ref objectFromCore;
		if (transform.GetElement(0, 0) == 1.0f && transform.GetElement(1, 1) == 1.0f && transform.GetElement(2, 2) == 1.0f)
		{
			_rotationCoreFromObject = null;
		}
		else
		{
			FloatQuaternion coreFromObjectRotation = default;
			coreFromObjectRotation.SetFromMatrix(in coreFromObject);
			coreFromObjectRotation.Normalize();
			_rotationCoreFromObject = coreFromObjectRotation;
		}
		if (_cacheObject != null)
		{
			ObjectCacheManager.InvalidCacheObject(this);
		}
	}

	internal void UpdateExactMinDistanceEventsOfObject()
	{
		RealSynapse? synapse, nextSynapse;
		for (synapse = this.GetFirstExactSynapse(); synapse != null; synapse = nextSynapse)
		{
			nextSynapse = synapse.GetNext();
			MinDistance minDistance = synapse.GetMinDistance();
			Core firstCore = minDistance.GetSynapse(0).GetObject().PhysicalCore;
			Core secondCore = minDistance.GetSynapse(1).GetObject().PhysicalCore;
			if (firstCore.MinDistanceEventTimestamp != secondCore.MinDistanceEventTimestamp)
			{
				minDistance.RecalculateMinDistance();
				if (minDistance.RecalculationResult == MinDistanceRecalculationResult.Success)
				{
					minDistance.UpdateExactMinDistanceEvents(false, MinDistanceEventHint.BigDelay);
				}
			}
		}
	}

	public bool DisableSimulation()
	{
		Core core = GetCore();
		if (core.PhysicallyUnmovable)
		{
			return true;
		}
		if (core.IsInReviveList)
		{
			core.Environment.RemoveReviveCore(core);
		}

		if (core.MovementState < MovementType.NotSimulated)
		{
			for (int objectIndex = core.Objects.Count() - 1; objectIndex >= 0; objectIndex--)
			{
				RealObject realObject = core.Objects.ElementAt(objectIndex);

				realObject.UnlinkContactPoints(true);
			}

			core.RotationWorldFromCoreCalmReference[0].Set(in core.RotationWorldFromCoreNextPsi);
			core.PositionWorldFromCoreCalmReference[0].Set(in core.PositionWorldFromCoreLastPsi);
			PhysicsTime nowTime = core.Environment.GetCurrentTime();
			const int ForcedCalmSeconds = 20;
			PhysicsTime calmReferenceTime = nowTime - ForcedCalmSeconds;
			core.TimeOfCalmReference[0] = calmReferenceTime;

			core.SimulationUnitOfCore.DoUnionFind();

			return core.SimulationUnitOfCore.CalculateMovementState(core.Environment);
		}
		return true;
	}

	public void ReviveObjectForSimulation()
	{
		if (this.GetMovementState() == MovementType.NotSimulated)
		{
			this.FrictionCore.SimulationUnitOfCore.ReviveForSimulation(this.FrictionCore.Environment);
		}
	}

	protected RealObject(Cluster cluster, SurfaceManager surfaceManager, RealObjectTemplate realObjectTemplate, in FloatQuaternion worldFromObjectRotation, in FloatPoint position)
		: base(cluster)
	{
		SerialNumber = GetEnvironment().GetNextSerialNumber();

		_exactSynapses = null;
		_invalidSynapses = null;
		_frictionSynapses = null;
		_surfaceManager = surfaceManager;
		OctreeEntry = null;
		Flags = default;
		_rotationCoreFromObject = null;
		_shiftCoreFromObject.SetToZero();
		_cacheObject = null;
		_controllerPhantom = null;

		NoCollisionGroupIdentifier = realObjectTemplate.GetNoCollisionGroupIdentifier();
		PhysicalCore = new Core(this, in worldFromObjectRotation, in position, realObjectTemplate.PhysicallyUnmovable);
		this.FrictionCore = PhysicalCore;
		this.OriginalCore = PhysicalCore;

		if (realObjectTemplate.PhysicallyUnmovable)
		{
			this.SetMovementState(MovementType.Static);
		}
		else
		{
			this.SetMovementState(MovementType.NotSimulated);
		}

		_defaultMaterial = realObjectTemplate.DefaultMaterial;

		this.ClientData = realObjectTemplate.ClientData;
	}

	protected override void Destruct()
	{
		_controllerPhantom?.Delete(); _controllerPhantom = null;
		GetHullManager().DeleteHullManager();
		ClearInternalReferences();

		{
			ObjectEvent eventDeleted = new ObjectEvent { RealObject = this };
			Environment.FireEventObjectDeleted(eventDeleted);
		}

		if (_cacheObject != null)
		{
			ObjectCacheManager.InvalidCacheObject(this);
		}

		PhysicalCore.UnlinkObjectAndMaybeDestroy(this);

		if (OriginalCore != PhysicalCore)
		{
			OriginalCore.UnlinkObjectAndMaybeDestroy(this);
		}

		if ((FrictionCore != OriginalCore) && (FrictionCore != PhysicalCore))
		{
			FrictionCore.UnlinkObjectAndMaybeDestroy(this);
		}

		_rotationCoreFromObject = null;

		base.Destruct();
	}

	public void DeleteSilently()
	{
		RealObject? deletedObject = this;
		deletedObject.Delete(); deletedObject = null;
	}

	internal void RecalculateInvalidMinDistancesOfObject()
	{
		RealSynapse? synapse, nextSynapse;

		for (synapse = _invalidSynapses; synapse != null; synapse = nextSynapse)
		{
			nextSynapse = synapse.GetNext();

			MinDistance minDistance = synapse.GetMinDistance();

			minDistance.RecalculateInvalidMinDistance();
			if (minDistance.RecalculationResult == MinDistanceRecalculationResult.Intrusion)
			{
				continue;
			}

			MinDistanceManager minDistanceManager = Environment.GetMinDistanceManager();
			minDistanceManager.RemoveInvalidMinDistance(minDistance);
			minDistanceManager.InsertExactMinDistance(minDistance);

			if (minDistance.GetLength() < 0)
			{
				continue;
			}
		}
	}

	internal void RecalculateExactMinDistancesOfObject()
	{
		RealSynapse? synapse, nextSynapse;
		MinDistanceManager minDistanceManager = Environment.GetMinDistanceManager();

		for (synapse = _exactSynapses; synapse != null; synapse = nextSynapse)
		{
			nextSynapse = synapse.GetNext();
			MinDistance minDistance = synapse.GetMinDistance();
			minDistanceManager.RecalculateExactMinDistance(minDistance);
		}
	}

	internal void GetAllNearMinDistances()
	{
		MovementType savedMovementState = PhysicalCore.MovementState;

		PhysicalCore.MovementState = MovementType.GetMinDistances;
		PhysicalCore.Environment.GetMinDistanceManager().RecheckOctreeElement(this);

		this.PhysicalCore.MovementState = savedMovementState;
	}

	public void RecheckCollisionFilter()
	{
		if (this.OctreeEntry != null)
		{
			PhysicalCore.Environment.GetMinDistanceManager().RecheckOctreeElement(this);
		}
	}

	internal void UnlinkContactPoints(bool silent)
	{
		FrictionSynapse? frictionSynapse;
		while ((frictionSynapse = this.GetFirstFrictionSynapse()) != null)
		{
			ContactPoint contactPoint = frictionSynapse.GetContactPoint();
			FrictionSystem frictionSystem = contactPoint.FrictionSystem;
			Core firstCore, secondCore;
			firstCore = contactPoint.GetSynapse(0).OwnerObject.FrictionCore;
			secondCore = contactPoint.GetSynapse(1).OwnerObject.FrictionCore;
			if (!silent)
			{
				firstCore.EnsureCoreToBeInSimulation();
				secondCore.EnsureCoreToBeInSimulation();
			}
			frictionSystem.DeleteContactPoint(contactPoint);
			if (frictionSystem._contactPointCount == 0)
			{
				frictionSystem.Delete();
			}
		}
	}

	internal void ClearInternalReferences()
	{
		UnlinkContactPoints(true);

		RealSynapse? synapse;
		while ((synapse = this.GetFirstExactSynapse()) != null)
		{
			MinDistance? minDistance = synapse.GetMinDistance();
			minDistance.Delete(); minDistance = null;
		}
	}

	public void GetWorldFromObjectAt(ref TransformMatrix worldFromObjectOut)
	{
		CalculateAtMatrix(GetEnvironment().GetCurrentTime(), ref worldFromObjectOut);
	}

	public void GetWorldFromObjectRotationAt(ref FloatQuaternion worldFromObjectRotation, ref FloatPoint position)
	{
		CalculateAtQuaternion(GetEnvironment().GetCurrentTime(), ref worldFromObjectRotation, ref position);
	}

	public void CalculateAtMatrix(PhysicsTime currentTime, ref TransformMatrix worldFromObjectOut)
	{
		FloatQuaternion worldFromObjectRotation = default;
		Core core = GetCore();
		core.CalculateRotationAt(currentTime, ref worldFromObjectRotation);
		core.CalculatePositionAt(currentTime, ref worldFromObjectOut.Translation);
		worldFromObjectRotation.GetRotationMatrix(ref worldFromObjectOut);

		if (!Flags.ShiftCoreFromObjectIsZero)
		{
			worldFromObjectOut.TransformPoint(in _shiftCoreFromObject, ref worldFromObjectOut.Translation);
		}

		if (_rotationCoreFromObject is { } coreFromObjectRotation)
		{
			worldFromObjectRotation.SetProduct(in worldFromObjectRotation, in coreFromObjectRotation);
			worldFromObjectRotation.GetRotationMatrix(ref worldFromObjectOut);
		}
	}

	public void CalculateAtQuaternion(PhysicsTime currentTime,
		ref FloatQuaternion worldFromObjectRotationOut,
		ref FloatPoint positionOut)
	{
		Core core = this.GetCore();
		core.CalculateRotationAt(currentTime, ref worldFromObjectRotationOut);
		core.CalculatePositionAt(currentTime, ref positionOut);

		if (!Flags.ShiftCoreFromObjectIsZero)
		{
			TransformMatrix worldFromObject = default;
			worldFromObjectRotationOut.GetRotationMatrix(ref worldFromObject);
			worldFromObject.Translation.Set(in positionOut);
			worldFromObject.TransformPoint(in _shiftCoreFromObject, ref positionOut);
		}

		if (_rotationCoreFromObject is { } coreFromObjectRotation)
		{
			worldFromObjectRotationOut.SetProduct(in worldFromObjectRotationOut, in coreFromObjectRotation);
		}
	}

	public void InitializeObjectCore(PhysicsEnvironment environment, RealObjectTemplate realObjectTemplate)
	{
		FloatPoint massCenter = default;
		FloatQuaternion massAxis = default;
		TransformMatrix objectFromCore = default;
		massAxis.SetIdentity();

		ObjectType objectType = GetObjectType();

		if (realObjectTemplate.MassCenterOverride is { } massCenterOverride)
		{
			massCenter.Set(in massCenterOverride.GetPosition());
		}
		else
		{
			_surfaceManager.GetMassCenter(ref massCenter);
		}

		massAxis.GetRotationMatrix(ref objectFromCore);
		objectFromCore.Translation.Set(in massCenter);

		SetNewObjectFromCore(in objectFromCore);

		Core core = GetCore();

		float radius = 0.0f, radiusDeviation = 0.0f;
		switch (objectType)
		{
			case ObjectType.Polygon:
				_surfaceManager.GetRadiusAndRadiusDeviationToGivenCenter(in massCenter, ref radius, ref radiusDeviation);
				break;
			case ObjectType.Ball:
				radius = 0.0f;
				radiusDeviation = 0.0f;
				break;
			default:
				throw PhysicsLog.FatalError();
		}
		radius += this.GetExtraRadius();

		core.SetRadius(radius, radiusDeviation);

		float mass = realObjectTemplate.Mass;
		if (realObjectTemplate.Mass < NumericLimits.WorldResolution)
		{
			mass = 1.0f;
		}
		ref FloatPoint rotationInertia = ref core._rotationInertia;

		if (realObjectTemplate.RotationInertiaIsFactor)
		{
			FloatPoint shapeRotationInertia = default;
			switch (objectType)
			{
				case ObjectType.Polygon:
					_surfaceManager.GetRotationInertia(ref shapeRotationInertia);
					break;
				case ObjectType.Ball:
					{
						float ballInertia = (2.0f / 5.0f) * radius * radius;
						shapeRotationInertia.Set(ballInertia, ballInertia, ballInertia);
						break;
					}
				default:
					throw PhysicsLog.FatalError();
			}

			rotationInertia.SetPairwiseProduct(in shapeRotationInertia, in realObjectTemplate.RotationInertia);
			rotationInertia.Multiply(mass);
		}
		else
		{
			rotationInertia.Set(in realObjectTemplate.RotationInertia);
		}

		if (realObjectTemplate.AutoCheckRotationInertia != 0.0f)
		{
			float minInertiaValue = rotationInertia.Length() * realObjectTemplate.AutoCheckRotationInertia;
			int axis;
			for (axis = 0; axis < 3; axis++)
			{
				if (rotationInertia.Coordinates[axis] < minInertiaValue)
				{
					rotationInertia.Coordinates[axis] = minInertiaValue;
				}
			}
		}

		rotationInertia.HesseValue = mass;

		core.SpeedDampFactor = (float)realObjectTemplate.SpeedDampFactor;
		core.RotationSpeedDampFactor.Set(in realObjectTemplate.RotationSpeedDampFactor);

		TransformMatrix coreFromObject = default;
		coreFromObject.SetOrthonormalInverse(in objectFromCore);

		core.RotationSpeed.SetToZero();
		core.Speed.SetToZero();

		core.RecalculateDerivedValues();
		core.TransformPsiMatricesCore(in objectFromCore);
		SimulationEvent simulationEvent = new SimulationEvent(environment, environment.GetNextPsiTime() - environment.GetCurrentTime());
		core.CalculateNextPsiMatrixZeroSpeed(simulationEvent);
	}

	public void GetGeometricCenterWorldSpace(ref FloatPoint geometricCenterOut)
	{
		ref readonly TransformMatrix worldFromCore = ref GetCore().GetWorldFromCorePsi();
		geometricCenterOut.Set(in worldFromCore.Translation);
	}

	public float GetGeometricRadius()
	{
		return GetCore().UpperLimitRadius;
	}

	public ResultCode ConvertPhantomToObject()
	{
		bool collisionWasEnabled = Flags.CollisionDetectionEnabled;
		EnableCollisionDetection(false);
		_controllerPhantom?.Delete(); _controllerPhantom = null;
		if (GetMovementState() == MovementType.StaticPhantom)
		{
			SetMovementState(MovementType.Static);
		}
		if (collisionWasEnabled)
		{
			EnableCollisionDetection(collisionWasEnabled);
		}
		return ResultCode.Success;
	}

	public PhantomController ConvertToPhantom(PhantomTemplate phantomTemplate)
	{
		_controllerPhantom?.Delete(); _controllerPhantom = null;
		_controllerPhantom = new PhantomController(this, phantomTemplate);
		return _controllerPhantom;
	}

	public void BeamObjectToNewPosition(in FloatQuaternion worldFromObjectRotation, in FloatPoint worldFromObjectPosition, bool optimizeForRepeatedCalls)
	{
		Core core = this.GetCore();
		FloatQuaternion worldFromCoreRotation = worldFromObjectRotation;
		FloatPoint worldFromCorePosition = worldFromObjectPosition;

		if (!Flags.ShiftCoreFromObjectIsZero)
		{
			TransformMatrix worldFromObject = default;
			worldFromObjectRotation.GetRotationMatrix(ref worldFromObject);

			worldFromObject.Translation.Set(in worldFromObjectPosition);
			FloatPoint inverseCoreFromObjectShift = default;
			inverseCoreFromObjectShift.SetNegative(in _shiftCoreFromObject);
			worldFromObject.TransformPoint(in inverseCoreFromObjectShift, ref worldFromCorePosition);
		}

		if (_rotationCoreFromObject is { } coreFromObjectRotation)
		{
			worldFromCoreRotation.SetUnitQuotient(in worldFromObjectRotation, in coreFromObjectRotation);
		}

		NextPsiSolver solver = new NextPsiSolver(core);
		solver.SetTransformation(in worldFromCoreRotation, in worldFromCorePosition, optimizeForRepeatedCalls);
	}

	public void AsyncAddSpeedObjectWorld(in FloatPoint speed)
	{
		this.EnsureInSimulation();
		this.PhysicalCore.SpeedChange.Add(in speed);
	}

	public void AsyncAddRotationSpeedObjectCore(in FloatPoint rotationSpeed)
	{
		this.EnsureInSimulation();
		Core core = this.GetCore();
		core.RotationSpeedChange.Add(in rotationSpeed);
	}

	public void AsyncPushObjectWorld(in FloatPoint positionWorld, in FloatPoint impulseWorld)
	{
		this.EnsureInSimulation();
		Core core = this.GetCore();
		TransformMatrix worldFromCore = default;
		core.CalculateAtMatrix(GetEnvironment().GetCurrentTime(), ref worldFromCore);

		FloatPoint impulseCore = default;
		FloatPoint positionCore = default;
		worldFromCore.InverseTransformPoint(in positionWorld, ref positionCore);
		worldFromCore.InverseTransformVector(in impulseWorld, ref impulseCore);
		core.AsyncPushCore(in positionCore, in impulseCore, in impulseWorld);
	}

	public void EnsureInSimulation()
	{
		if (this.GetMovementState() != MovementType.NotSimulated)
		{
			this.GetCore().ResetFreezeCheckValues();
		}
		else
		{
			Environment.AddReviveCore(this.FrictionCore);
		}
	}
}
