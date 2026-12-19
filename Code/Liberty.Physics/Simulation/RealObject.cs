using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;
using Liberty.Physics.World;
using System.Diagnostics;

namespace Liberty.Physics.Simulation;

internal class RealObject : RealObjectFast, ISerialNumbered
{
	public ObjectCache GetCacheObject()
	{
		if (_cacheObject == null)
		{
			PhysicsEnvironment environment = Environment;
			_cacheObject = environment.CacheObjectManager.GetCacheObject(this);
		}
		_cacheObject._referenceCount++;
		if (this.Flags.ObjectMovementState.IsSimulated())
		{
			PhysicsEnvironment environment = Environment;
			if (environment.CurrentTimeCode > _cacheObject._validUntilTimeCode)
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
			PhysicsEnvironment environment = Environment;
			_cacheObject = environment.CacheObjectManager.GetCacheObject(this);
		}
		if (this.Flags.ObjectMovementState.IsSimulated())
		{
			PhysicsEnvironment environment = Environment;
			if (environment.CurrentTimeCode > _cacheObject._validUntilTimeCode)
			{
				_cacheObject.UpdateCacheObject();
			}
		}
		return _cacheObject;
	}

	public const int NoCollisionGroupStringLength = 8;

	public SurfaceManager SurfaceManager;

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

	public OctreeElement RequiredOctreeEntry => OctreeEntry ?? throw new InvalidOperationException("The object is not in collision detection.");

	public World.IPhysicsObjectUser? ClientData;

	public void ChangeMass(float newMass) => this.PhysicalCore.SetMass(newMass);

	public void EnableCollisionDetection(bool enable)
	{
		if (enable)
		{
			if (!this.Flags.CollisionDetectionEnabled)
			{
				Environment.MinDistanceManager.EnableCollisionDetectionForObject(this);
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
			ShiftCoreFromObject.SetToZero();
		}
		else
		{
			ShiftCoreFromObject.Set(in coreFromObject.Translation);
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
		for (synapse = this.ExactSynapses; synapse != null; synapse = nextSynapse)
		{
			nextSynapse = synapse.GetNext();
			MinDistance minDistance = synapse.GetMinDistance();
			Core firstCore = minDistance.GetSynapse(0).LinkedObject.PhysicalCore;
			Core secondCore = minDistance.GetSynapse(1).LinkedObject.PhysicalCore;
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
		Core core = PhysicalCore;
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
			for (int objectIndex = core.Objects.Count - 1; objectIndex >= 0; objectIndex--)
			{
				RealObject realObject = core.Objects[objectIndex];

				realObject.UnlinkContactPoints(true);
			}

			core.RotationWorldFromCoreCalmReference[0].Set(in core.RotationWorldFromCoreNextPsi);
			core.PositionWorldFromCoreCalmReference[0].Set(in core.PositionWorldFromCoreLastPsi);
			PhysicsTime nowTime = core.Environment.CurrentTime;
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
		if (this.Flags.ObjectMovementState == MovementType.NotSimulated)
		{
			this.FrictionCore.SimulationUnitOfCore.ReviveForSimulation(this.FrictionCore.Environment);
		}
	}

	protected RealObject(Cluster cluster, SurfaceManager surfaceManager, RealObjectTemplate realObjectTemplate, in FloatQuaternion worldFromObjectRotation, in FloatPoint position)
		: base(cluster)
	{
		SerialNumber = Environment.NextSerialNumber();

		ExactSynapses = null;
		InvalidSynapses = null;
		FrictionSynapses = null;
		SurfaceManager = surfaceManager;
		OctreeEntry = null;
		Flags = default;
		_rotationCoreFromObject = null;
		ShiftCoreFromObject.SetToZero();
		_cacheObject = null;
		ControllerPhantom = null;

		NoCollisionGroupIdentifier = realObjectTemplate.NoCollisionGroupIdentifier;
		PhysicalCore = new Core(this, in worldFromObjectRotation, in position, realObjectTemplate.PhysicallyUnmovable);
		this.FrictionCore = PhysicalCore;
		this.OriginalCore = PhysicalCore;

		if (realObjectTemplate.PhysicallyUnmovable)
		{
			this.Flags.ObjectMovementState = MovementType.Static;
		}
		else
		{
			this.Flags.ObjectMovementState = MovementType.NotSimulated;
		}

		_defaultMaterial = realObjectTemplate.DefaultMaterial;
	}

	public override void Delete()
	{
		ControllerPhantom?.Delete(); ControllerPhantom = null;
		HullManager.DeleteHullManager();
		ClearInternalReferences();

		Environment.World.ObjectChanged(this, PhysicsObjectEvent.Deleted);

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

		base.Delete();
	}

	public void DeleteSilently()
	{
		RealObject? deletedObject = this;
		deletedObject.Delete(); deletedObject = null;
	}

	internal void RecalculateInvalidMinDistancesOfObject()
	{
		RealSynapse? synapse, nextSynapse;

		for (synapse = InvalidSynapses; synapse != null; synapse = nextSynapse)
		{
			nextSynapse = synapse.GetNext();

			MinDistance minDistance = synapse.GetMinDistance();

			minDistance.RecalculateInvalidMinDistance();
			if (minDistance.RecalculationResult == MinDistanceRecalculationResult.Intrusion)
			{
				continue;
			}

			MinDistanceManager minDistanceManager = Environment.MinDistanceManager;
			minDistanceManager.RemoveInvalidMinDistance(minDistance);
			minDistanceManager.InsertExactMinDistance(minDistance);

			if (minDistance.Length < 0)
			{
				continue;
			}
		}
	}

	internal void RecalculateExactMinDistancesOfObject()
	{
		RealSynapse? synapse, nextSynapse;
		MinDistanceManager minDistanceManager = Environment.MinDistanceManager;

		for (synapse = ExactSynapses; synapse != null; synapse = nextSynapse)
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
		PhysicalCore.Environment.MinDistanceManager.RecheckOctreeElement(this);

		this.PhysicalCore.MovementState = savedMovementState;
	}

	public void RecheckCollisionFilter()
	{
		if (this.OctreeEntry != null)
		{
			PhysicalCore.Environment.MinDistanceManager.RecheckOctreeElement(this);
		}
	}

	internal void UnlinkContactPoints(bool silent)
	{
		FrictionSynapse? frictionSynapse;
		while ((frictionSynapse = this.FrictionSynapses) != null)
		{
			ContactPoint contactPoint = frictionSynapse.ContactPoint;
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
		while ((synapse = this.ExactSynapses) != null)
		{
			MinDistance? minDistance = synapse.GetMinDistance();
			minDistance.Delete(); minDistance = null;
		}
	}

	public void GetWorldFromObjectAt(ref TransformMatrix worldFromObjectOut) => CalculateAtMatrix(Environment.CurrentTime, ref worldFromObjectOut);

	public void GetWorldFromObjectRotationAt(ref FloatQuaternion worldFromObjectRotation, ref FloatPoint position) =>
		CalculateAtQuaternion(Environment.CurrentTime, ref worldFromObjectRotation, ref position);

	public void CalculateAtMatrix(PhysicsTime currentTime, ref TransformMatrix worldFromObjectOut)
	{
		FloatQuaternion worldFromObjectRotation = default;
		Core core = PhysicalCore;
		core.CalculateRotationAt(currentTime, ref worldFromObjectRotation);
		core.CalculatePositionAt(currentTime, ref worldFromObjectOut.Translation);
		worldFromObjectRotation.GetRotationMatrix(ref worldFromObjectOut);

		if (!Flags.ShiftCoreFromObjectIsZero)
		{
			worldFromObjectOut.TransformPoint(in ShiftCoreFromObject, ref worldFromObjectOut.Translation);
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
		Core core = this.PhysicalCore;
		core.CalculateRotationAt(currentTime, ref worldFromObjectRotationOut);
		core.CalculatePositionAt(currentTime, ref positionOut);

		if (!Flags.ShiftCoreFromObjectIsZero)
		{
			TransformMatrix worldFromObject = default;
			worldFromObjectRotationOut.GetRotationMatrix(ref worldFromObject);
			worldFromObject.Translation.Set(in positionOut);
			worldFromObject.TransformPoint(in ShiftCoreFromObject, ref positionOut);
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

		ObjectType objectType = Type;

		if (realObjectTemplate.MassCenterOverride is { } massCenterOverride)
		{
			massCenter.Set(in massCenterOverride.Translation);
		}
		else
		{
			SurfaceManager.GetMassCenter(ref massCenter);
		}

		massAxis.GetRotationMatrix(ref objectFromCore);
		objectFromCore.Translation.Set(in massCenter);

		SetNewObjectFromCore(in objectFromCore);

		Core core = PhysicalCore;

		float radius = 0.0f, radiusDeviation = 0.0f;
		switch (objectType)
		{
			case ObjectType.Polygon:
				SurfaceManager.GetRadiusAndRadiusDeviationToGivenCenter(in massCenter, ref radius, ref radiusDeviation);
				break;
			case ObjectType.Ball:
				radius = 0.0f;
				radiusDeviation = 0.0f;
				break;
			default:
				throw new UnreachableException();
		}
		radius += this.ExtraRadius;

		core.SetRadius(radius, radiusDeviation);

		float mass = realObjectTemplate.Mass;
		if (realObjectTemplate.Mass < NumericLimits.WorldResolution)
		{
			mass = 1.0f;
		}
		ref FloatPoint rotationInertia = ref core.RotationInertia;

		if (realObjectTemplate.RotationInertiaIsFactor)
		{
			FloatPoint shapeRotationInertia = default;
			switch (objectType)
			{
				case ObjectType.Polygon:
					SurfaceManager.GetRotationInertia(ref shapeRotationInertia);
					break;
				case ObjectType.Ball:
					{
						float ballInertia = (2.0f / 5.0f) * radius * radius;
						shapeRotationInertia.Set(ballInertia, ballInertia, ballInertia);
						break;
					}
				default:
					throw new UnreachableException();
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
		SimulationEvent simulationEvent = new SimulationEvent(environment, environment.TimeOfNextPsi - environment.CurrentTime);
		core.CalculateNextPsiMatrixZeroSpeed(simulationEvent);
	}

	public void GetGeometricCenterWorldSpace(ref FloatPoint geometricCenterOut)
	{
		ref readonly TransformMatrix worldFromCore = ref PhysicalCore.WorldFromCoreLastPsi;
		geometricCenterOut.Set(in worldFromCore.Translation);
	}

	public float GetGeometricRadius() => PhysicalCore.UpperLimitRadius;

	public ResultCode ConvertPhantomToObject()
	{
		bool collisionWasEnabled = Flags.CollisionDetectionEnabled;
		EnableCollisionDetection(false);
		ControllerPhantom?.Delete(); ControllerPhantom = null;
		if (Flags.ObjectMovementState == MovementType.StaticPhantom)
		{
			Flags.ObjectMovementState = MovementType.Static;
		}
		if (collisionWasEnabled)
		{
			EnableCollisionDetection(collisionWasEnabled);
		}
		return ResultCode.Success;
	}

	public PhantomController ConvertToPhantom(bool manageIntrudingObjects, bool fullCollision)
	{
		ControllerPhantom?.Delete(); ControllerPhantom = null;
		ControllerPhantom = new PhantomController(this, manageIntrudingObjects, fullCollision);
		return ControllerPhantom;
	}

	public void BeamObjectToNewPosition(in FloatQuaternion worldFromObjectRotation, in FloatPoint worldFromObjectPosition, bool optimizeForRepeatedCalls)
	{
		Core core = this.PhysicalCore;
		FloatQuaternion worldFromCoreRotation = worldFromObjectRotation;
		FloatPoint worldFromCorePosition = worldFromObjectPosition;

		if (!Flags.ShiftCoreFromObjectIsZero)
		{
			TransformMatrix worldFromObject = default;
			worldFromObjectRotation.GetRotationMatrix(ref worldFromObject);

			worldFromObject.Translation.Set(in worldFromObjectPosition);
			FloatPoint inverseCoreFromObjectShift = default;
			inverseCoreFromObjectShift.SetNegative(in ShiftCoreFromObject);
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
		Core core = this.PhysicalCore;
		core.RotationSpeedChange.Add(in rotationSpeed);
	}

	public void AsyncPushObjectWorld(in FloatPoint positionWorld, in FloatPoint impulseWorld)
	{
		this.EnsureInSimulation();
		Core core = this.PhysicalCore;
		TransformMatrix worldFromCore = default;
		core.CalculateAtMatrix(Environment.CurrentTime, ref worldFromCore);

		FloatPoint impulseCore = default;
		FloatPoint positionCore = default;
		worldFromCore.InverseTransformPoint(in positionWorld, ref positionCore);
		worldFromCore.InverseTransformVector(in impulseWorld, ref impulseCore);
		core.AsyncPushCore(in positionCore, in impulseCore, in impulseWorld);
	}

	public void EnsureInSimulation()
	{
		if (this.Flags.ObjectMovementState != MovementType.NotSimulated)
		{
			this.PhysicalCore.ResetFreezeCheckValues();
		}
		else
		{
			Environment.AddReviveCore(this.FrictionCore);
		}
	}
}
