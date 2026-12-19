using System.Diagnostics;
using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Physics.Collisions;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;
using Liberty.Physics.World;
using System.Collections.Generic;

namespace Liberty.Physics.Simulation;

internal class Core : CoreFast, ISerialNumbered
{
	public void CalculateRotationAt(PhysicsTime currentTime, ref FloatQuaternion rotation)
	{
		float timeSinceLastPsi = currentTime - TimeOfLastPsi;
		rotation.SetInterpolateSmoothly(in RotationWorldFromCoreLastPsi, in RotationWorldFromCoreNextPsi, timeSinceLastPsi * InverseDeltaTime);
	}

	public void CalculatePositionAt(PhysicsTime currentTime, ref FloatPoint position)
	{
		float timeSinceLastPsi = currentTime - TimeOfLastPsi;
		position.AddMultiple(in PositionWorldFromCoreLastPsi, in DeltaWorldFromCorePsis, timeSinceLastPsi);
	}

	public void ClipVelocity(ref FloatPoint velocity, ref FloatPoint angularVelocity)
	{
		AnomalyManager anomalyManager = Environment.AnomalyManager;
		float squareRotationSpeed = angularVelocity.SquaredLength();
		float maxRotationSpeed = anomalyManager.MaxAngularVelocityPerPsi * Environment.InverseDeltaPsiTime;
		float squaredMaxRotationSpeed = maxRotationSpeed * maxRotationSpeed;
		if (squareRotationSpeed > squaredMaxRotationSpeed)
		{
			anomalyManager.MaxAngularVelocityExceeded(this, ref angularVelocity);
		}

		float maxSpeed = anomalyManager.MaxVelocity;
		float squaredMaxSpeed = maxSpeed * maxSpeed;
		float squareSpeed = velocity.SquaredLength();
		if (squareSpeed > squaredMaxSpeed)
		{
			anomalyManager.MaxVelocityExceeded(ref velocity);
		}
	}

	public const float ObjectMovingFastSpeed = 1.0f;

	public int SerialNumber;
	int ISerialNumbered.SerialNumber => SerialNumber;

	public List<IController> ControllersOfCore = new List<IController>();
	public PhysicsEnvironment Environment;

	public SimulationUnit SimulationUnitOfCore;

	public FixedArray2<PhysicsTime> TimeOfCalmReference;
	public FixedArray2<FloatQuaternion> RotationWorldFromCoreCalmReference;
	public FixedArray2<FloatPoint> PositionWorldFromCoreCalmReference;

	public Core? UnionFindParent;
	public OldSyncRotation? OldSyncInfo;
	public OldSyncRotation RequiredOldSyncInfo => OldSyncInfo ?? throw new InvalidOperationException("The core has no saved rotation state.");

	public int MinDistanceEventTimestamp;

	public void CalculateNextPsiMatrix(List<Core> coresNeedingNextPsiMatrix) => coresNeedingNextPsiMatrix.Add(this);

	public void EnsureCoreInSimulationDelayed() => Environment.AddReviveCore(this);

	public bool ReviveSimulationCore()
	{
		Core core = this;

		for (int objectIndex = core.Objects.Count - 1; objectIndex >= 0; objectIndex--)
		{
			RealObject realObject = core.Objects[objectIndex];
			realObject.Flags.ObjectMovementState = MovementType.Moving;
		}

		core.InitializeCoreForSimulation();
		SimulationEvent simulationEvent = new SimulationEvent(Environment, Environment.TimeOfNextPsi - Environment.CurrentTime);
		core.CalculateNextPsiMatrixZeroSpeed(simulationEvent);

		bool frictionSystemWasGrown = core.GrowFrictionSystem();

		for (int objectIndex = core.Objects.Count - 1; objectIndex >= 0; objectIndex--)
		{
			RealObject realObject = core.Objects[objectIndex];
			core.Environment.World.ObjectChanged(realObject, PhysicsObjectEvent.Revived);
		}

		return frictionSystemWasGrown;
	}

	public void FireEventObjectFrozen()
	{
		for (int objectIndex = this.Objects.Count - 1; objectIndex >= 0; objectIndex--)
		{
			RealObject realObject = this.Objects[objectIndex];
			this.Environment.World.ObjectChanged(realObject, PhysicsObjectEvent.Frozen);
		}
	}

	public void FreezeSimulationCore()
	{
		Core core = this;
		core.StopPhysicalMovement();

		FireEventObjectFrozen();
	}

	internal const float MinimalTranslationSpeedPerPsiShort = 0.01f;
	internal const float MinimalRotationSpeedPerPsiShort = 0.005f;
	internal const float MinimalTranslationSpeedPerPsiLong = 0.1f;
	internal const float MinimalRotationSpeedPerPsiLong = 0.2f;

	internal const float ForcedCalmDownTime = 4.0f;

	internal const float FreezeCheckTime = 0.3f;

	public void GetSurfaceSpeedOnTest(in FloatPoint corePoint,
		in FloatPoint centerSpeedWorld,
		in FloatPoint rotationSpeedCore,
		ref FloatPoint speedWorldOut)
	{
		FloatPoint speedCore = default;
		speedCore.CalculateCrossProduct(in rotationSpeedCore, in corePoint);
		this.WorldFromCoreLastPsi.TransformVector(in speedCore, ref speedWorldOut);
		speedWorldOut.Add(in centerSpeedWorld);
	}

	public void GetSurfaceSpeedWorld(in FloatPoint positionWorld, ref FloatPoint speedWorldOut)
	{
		FloatPoint angularVelocityWorld = default;
		WorldFromCoreLastPsi.TransformVector(in this.RotationSpeed, ref angularVelocityWorld);
		FloatPoint relativePosition = positionWorld - WorldFromCoreLastPsi.Translation;
		FloatPoint rotationalSpeed = default; rotationalSpeed.CalculateCrossProduct(in angularVelocityWorld, in relativePosition);
		speedWorldOut.Add(in Speed, in rotationalSpeed);
	}

	public static void GetSurfaceSpeedDifferenceOnTest(Core thisCore, Core otherCore,
		in FloatPoint thisCorePoint, in FloatPoint otherCorePoint,
		in FloatPoint thisTranslationSpeed, in FloatPoint thisRotationSpeed,
		in FloatPoint otherTranslationSpeed, in FloatPoint otherRotationSpeed,
		ref FloatPoint speedDifferenceOut)
	{
		FloatPoint thisSurfaceSpeed = default, otherSurfaceSpeed = default;
		if (!thisCore.PhysicallyUnmovable)
		{
			thisCore.GetSurfaceSpeedOnTest(in thisCorePoint, in thisTranslationSpeed, in thisRotationSpeed, ref thisSurfaceSpeed);
		}
		else
		{
			thisSurfaceSpeed.SetToZero();
		}

		if (!otherCore.PhysicallyUnmovable)
		{
			otherCore.GetSurfaceSpeedOnTest(in otherCorePoint, in otherTranslationSpeed, in otherRotationSpeed, ref otherSurfaceSpeed);
		}
		else
		{
			otherSurfaceSpeed.SetToZero();
		}
		speedDifferenceOut.Subtract(in thisSurfaceSpeed, in otherSurfaceSpeed);
	}

	public float CalculateWorstCaseVirtualMass(in FloatPoint corePoint)
	{
		FloatPoint worstDirection = default;
		worstDirection.Coordinates[0] = corePoint.Coordinates[1] * corePoint.Coordinates[1] + corePoint.Coordinates[2] * corePoint.Coordinates[2];
		worstDirection.Coordinates[1] = corePoint.Coordinates[0] * corePoint.Coordinates[0] + corePoint.Coordinates[2] * corePoint.Coordinates[2];
		worstDirection.Coordinates[2] = corePoint.Coordinates[0] * corePoint.Coordinates[0] + corePoint.Coordinates[1] * corePoint.Coordinates[1];
		worstDirection.SetPairwiseProduct(in worstDirection, in this.InverseRotationInertia);
		float maxInverseInertia = worstDirection.Coordinates[0];
		if (worstDirection.Coordinates[1] > maxInverseInertia)
		{
			maxInverseInertia = worstDirection.Coordinates[1];
		}
		if (worstDirection.Coordinates[2] > maxInverseInertia)
		{
			maxInverseInertia = worstDirection.Coordinates[2];
		}
		float inverseVirtualMass = this.InverseMass + maxInverseInertia;

		float virtualMass = 1.0f / inverseVirtualMass;
		return virtualMass;
	}

	public void ReviveAdjacentToUnmovable()
	{
		int objectIndex;
		for (objectIndex = this.Objects.Count - 1; objectIndex >= 0; objectIndex--)
		{
			RealObject realObject = this.Objects[objectIndex];
			FrictionSynapse? frictionSynapse, nextSynapse;
			ContactPoint? contactPoint;
			FrictionSystem frictionSystem;
			frictionSynapse = realObject.FrictionSynapses;
			while (frictionSynapse != null)
			{
				nextSynapse = frictionSynapse.Next;

				contactPoint = frictionSynapse.ContactPoint;
				frictionSystem = contactPoint.FrictionSystem;
				frictionSystem.UnionFindNecessary = true;
				Core otherCore;
				otherCore = contactPoint.GetSynapse(0).OwnerObject.PhysicalCore;
				if (otherCore == this)
				{
					otherCore = contactPoint.GetSynapse(1).OwnerObject.PhysicalCore;
				}
				if (otherCore.PhysicallyUnmovable)
				{
					contactPoint.Delete();
				}
				else
				{
					otherCore.EnsureAllCoreObjectsInSimulation();
					contactPoint.RecalculateFrictionValues();
					LongTermImpactSolver impactSolver = new LongTermImpactSolver();
					contactPoint.ReadMaterialsForContactSituation(impactSolver);
					contactPoint.CalculateWorstCaseVirtualMass();
				}
				frictionSynapse = nextSynapse;
			}
		}
	}

	public void ValuesChangedRecalculateRedundants()
	{
		int objectIndex;

		RecalculateDerivedValues();

		MovementType objectMovementState;
		if (this.PhysicallyUnmovable)
		{
			objectMovementState = MovementType.Static;
			this.MovementState = MovementType.NotSimulated;
		}
		else
		{
			if (this.MovementState > MovementType.NotSimulated)
			{
				this.MovementState = MovementType.NotSimulated;
			}
			objectMovementState = MovementState;
		}

		for (objectIndex = this.Objects.Count - 1; objectIndex >= 0; objectIndex--)
		{
			RealObject realObject = this.Objects[objectIndex];
			realObject.Flags.ObjectMovementState = objectMovementState;
		}

		if (!this.PhysicallyUnmovable)
		{
			this.EnsureCoreToBeInSimulation();

			for (objectIndex = this.Objects.Count - 1; objectIndex >= 0; objectIndex--)
			{
				RealObject realObject = this.Objects[objectIndex];

				FrictionSynapse? frictionSynapse = realObject.FrictionSynapses;
				if (frictionSynapse == null)
				{
					continue;
				}

				FrictionSystem frictionSystem = frictionSynapse.ContactPoint.FrictionSystem;
				for (; frictionSynapse != null; frictionSynapse = frictionSynapse.Next)
				{
					ContactPoint contactPoint = frictionSynapse.ContactPoint;
					FrictionSystem nextFrictionSystem = contactPoint.FrictionSystem;
					if (nextFrictionSystem != frictionSystem)
					{
						frictionSystem.MergeFrictionSystem(nextFrictionSystem);
					}
					LongTermImpactSolver impactSolver = new LongTermImpactSolver();
					contactPoint.RecalculateFrictionValues();
					contactPoint.ReadMaterialsForContactSituation(impactSolver);
					contactPoint.CalculateWorstCaseVirtualMass();
				}
			}
		}
		else
		{
			this.StopMovementWithoutCollisionRecheck();

			ReviveAdjacentToUnmovable();

			for (objectIndex = this.Objects.Count - 1; objectIndex >= 0; objectIndex--)
			{
				RealObject realObject = this.Objects[objectIndex];
				FrictionSynapse? frictionSynapse, nextSynapse;
				ContactPoint contactPoint;
				frictionSynapse = realObject.FrictionSynapses;
				while (frictionSynapse != null)
				{
					nextSynapse = frictionSynapse.Next;
					contactPoint = frictionSynapse.ContactPoint;
					Core otherCore;
					otherCore = contactPoint.GetSynapse(0).OwnerObject.PhysicalCore;
					if (otherCore == this)
					{
						otherCore = contactPoint.GetSynapse(1).OwnerObject.PhysicalCore;
					}

					frictionSynapse = nextSynapse;
				}
			}
		}
	}

	public float CalculateCorrectVirtualMass(in FloatPoint corePoint, in FloatPoint directionCore, in FloatPoint directionWorld)
	{
		FloatPoint testCenterSpeed = default, testRotationSpeed = default;
		this.TestPushCore(in corePoint, in directionCore, in directionWorld, ref testCenterSpeed, ref testRotationSpeed);

		FloatPoint testSurfaceSpeed = default;
		this.GetSurfaceSpeedOnTest(in corePoint, in testCenterSpeed, in testRotationSpeed, ref testSurfaceSpeed);
		float speedAfterTestPush = testSurfaceSpeed.Length();
		return 1.0f / speedAfterTestPush;
	}

	public float GetEnergyOnTest(in FloatPoint speed, in FloatPoint rotationSpeed)
	{
		float energy = speed.SquaredLength() * this.Mass;
		FloatPoint squaredRotationSpeed = default;
		squaredRotationSpeed.SetPairwiseProduct(in rotationSpeed, in rotationSpeed);
		energy += squaredRotationSpeed.DotProduct(in RotationInertia);
		return 0.5f * energy;
	}

	public void SetRadius(float upperLimit, float maxDeviation)
	{
		UpperLimitRadius = upperLimit;
		MaxSurfaceDeviation = maxDeviation;
	}

	public void CalculateAtMatrix(PhysicsTime currentTime, ref TransformMatrix worldFromCoreOut)
	{
		while (MovementState.IsSimulated())
		{
			float timeSinceLastPsi = currentTime - TimeOfLastPsi;
			if (timeSinceLastPsi == 0.0f) break;
			FloatQuaternion rotation = default;
			rotation.SetInterpolateSmoothly(in RotationWorldFromCoreLastPsi, in RotationWorldFromCoreNextPsi, timeSinceLastPsi * InverseDeltaTime);
			rotation.GetRotationMatrix(ref worldFromCoreOut);
			worldFromCoreOut.Translation.AddMultiple(in PositionWorldFromCoreLastPsi, in DeltaWorldFromCorePsis, timeSinceLastPsi);
			return;
		}
		worldFromCoreOut = WorldFromCoreLastPsi;
	}

	public void AbortAllAsyncPushes()
	{
		this.RotationSpeedChange.SetToZero();
		this.SpeedChange.SetToZero();
	}

	public void GlobalDampCore(float deltaTime)
	{
		Core core = this;

		if (core.MovementState >= MovementType.Slow)
		{
			float slowExtraDamping = 0.1f;
			FloatPoint slowExtraRotationDamping = new FloatPoint(slowExtraDamping, slowExtraDamping, slowExtraDamping);
			FloatPoint rotationDampFactor = core.RotationSpeedDampFactor + slowExtraRotationDamping;

			core.DampObject(deltaTime,
				in rotationDampFactor,
				core.SpeedDampFactor + slowExtraDamping);
		}
		else
		{
			core.DampObject(deltaTime,
				in core.RotationSpeedDampFactor,
				core.SpeedDampFactor);
		}
	}

	public void AsyncCenterPushCoreMultipleWorld(in FloatPoint deltaSpeed, float factor) =>
		this.SpeedChange.AddMultiple(in deltaSpeed, factor * InverseMass);

	public void DampObject(float deltaTime, in FloatPoint rotationFactor, float speedFactor)
	{
		FloatPoint rotationDamping = rotationFactor * deltaTime;

		float squaredLength = rotationDamping.SquaredLength();

		FloatPoint rotationScale = default;
		if (squaredLength < 0.5f)
		{
			rotationScale.Set(1.0f - rotationDamping.Coordinates[0], 1.0f - rotationDamping.Coordinates[1], 1.0f - rotationDamping.Coordinates[2]);
		}
		else
		{
			rotationScale.Set(MathF.Exp(-rotationDamping.Coordinates[0]),
				MathF.Exp(-rotationDamping.Coordinates[1]),
				MathF.Exp(-rotationDamping.Coordinates[2]));
		}

		float speedDamping = speedFactor * deltaTime;
		if (speedDamping < 0.9f)
		{
			speedFactor = 1.0f - speedDamping;
		}
		else
		{
			speedFactor = MathF.Exp(-speedDamping);
		}
		Core core = this;
		core.RotationSpeed.SetPairwiseProduct(in core.RotationSpeed, in rotationScale);
		core.Speed.Multiply(speedFactor);
	}

	public void SetRotationInertia(in FloatPoint rotationInertia)
	{
		RotationInertia.Set(in rotationInertia);
		this.RecalculateDerivedValues();
	}

	public void AsyncPushCore(in FloatPoint corePoint,
		in FloatPoint impulseInCore,
		in FloatPoint impulseInWorld)
	{
		FloatPoint rotationChange = default, centerChange = default;
		this.TestPushCore(in corePoint, in impulseInCore, in impulseInWorld, ref centerChange, ref rotationChange);

		RotationSpeedChange.Add(in rotationChange);
		SpeedChange.Add(in centerChange);
	}

	public void AsyncRotationPushCoreMultipleWorld(in FloatPoint angularImpulseWorld, float factor)
	{
		ref readonly TransformMatrix worldFromCore = ref WorldFromCoreLastPsi;
		FloatPoint angularImpulseCore = default;
		worldFromCore.InverseTransformVector(in angularImpulseWorld, ref angularImpulseCore);

		FloatPoint angularVelocityChange = default;
		angularVelocityChange.SetPairwiseProduct(in angularImpulseCore, in InverseRotationInertia);
		RotationSpeedChange.AddMultiple(in angularVelocityChange, factor);
	}

	public void TestPushCore(in FloatPoint corePoint,
		in FloatPoint impulseInCore, in FloatPoint impulseInWorld,
		ref FloatPoint speedOut, ref FloatPoint rotationOut)
	{
		FloatPoint angularImpulse = default;
		angularImpulse.CalculateCrossProduct(in corePoint, in impulseInCore);
		rotationOut.SetPairwiseProduct(in angularImpulse, in this.InverseRotationInertia);
		speedOut.SetMultiple(in impulseInWorld, this.InverseMass);
	}

	public void AsyncRotationPushCoreMultipleCore(in FloatPoint normalizedCoreAxis, float rotationImpulse)
	{
		FloatPoint angularVelocityChange = default;
		angularVelocityChange.SetPairwiseProduct(in normalizedCoreAxis, in InverseRotationInertia);
		RotationSpeedChange.AddMultiple(in angularVelocityChange, rotationImpulse);
	}

	public void CommitAllAsyncPushes()
	{
		this.RotationSpeed.Add(in this.RotationSpeedChange);
		this.Speed.Add(in this.SpeedChange);
		this.SpeedChange.SetToZero();
		this.RotationSpeedChange.SetToZero();
	}

	public void CalculateNextPsiMatrixZeroSpeed(SimulationEvent simulationEvent)
	{
		InverseDeltaTime = simulationEvent.InverseDeltaTime;

		RotationWorldFromCoreNextPsi = RotationWorldFromCoreLastPsi;

		this.AbsoluteOmega = 0.0f;
		this.Speed.SetToZero();
		this.DeltaWorldFromCorePsis.SetToZero();
		this.CurrentSpeed = 0.0f;
		this.MaxSurfaceRotationSpeed = 0.0f;
		this.RotationAxisWorldSpace.Set(1.0f, 0.0f, 0.0f);
	}

	public void LinkObject(RealObject realObject) => this.Objects.Add(realObject);

	public void UnlinkObjectAndMaybeDestroy(RealObject realObject)
	{
		this.Objects.RemoveLast(realObject);
		if (this.Objects.Count == 0)
		{
			if (MovementState.IsSimulated())
			{
				this.StopPhysicalMovement();
			}

			this.Delete();
		}
	}

	public void StopMovementWithoutCollisionRecheck()
	{
		this.MovementState = MovementType.NotSimulated;
		this.Speed.SetToZero();
		this.RotationSpeed.SetToZero();
		this.SpeedChange.SetToZero();
		this.RotationSpeedChange.SetToZero();
		this.DeltaWorldFromCorePsis.SetToZero();

		SimulationEvent simulationEvent = new SimulationEvent(Environment);
		CalculateNextPsiMatrixZeroSpeed(simulationEvent);
	}

	public void StopPhysicalMovement()
	{
		StopMovementWithoutCollisionRecheck();
		PhysicsTime time = Environment.CurrentTime;
		for (int objectIndex = Objects.Count - 1; objectIndex >= 0; objectIndex--)
		{
			RealObject realObject = this.Objects[objectIndex];
			realObject.Flags.ObjectMovementState = MovementType.NotSimulated;
			Environment.MinDistanceManager.RecheckOctreeElement(realObject);
			HullManager hullManager = realObject.HullManager;
			hullManager.ExitHullForSimulation(time);
			if (realObject._cacheObject != null)
			{
				ObjectCacheManager.InvalidCacheObject(realObject);
			}
		}
	}

	public void ResetFreezeCheckValues()
	{
		PhysicsTime time = Environment.CurrentTime;
		this.TimeOfCalmReference[0] = time.Time;
		this.TimeOfCalmReference[1] = time.Time;
	}

	public void InitializeCoreForSimulation()
	{
		MovementState = MovementType.Moving;

		PhysicsTime time = Environment.CurrentTime;

		PhysicsTime lastTime = time - Environment.DeltaPsiTime;
		this.TimeOfLastPsi = lastTime;

		ResetFreezeCheckValues();

		this.TimeOfLastPsi = time;
		for (int objectIndex = Objects.Count - 1; objectIndex >= 0; objectIndex--)
		{
			RealObject realObject = this.Objects[objectIndex];
			realObject.Flags.ObjectMovementState = MovementType.Moving;
			HullManager hullManager = realObject.HullManager;
			hullManager.InitializeHullForSimulation();
			realObject.GetAllNearMinDistances();
		}
	}

	public void SynchronizeWithRotationZ()
	{
		OldSyncInfo = new OldSyncRotation();
		OldSyncInfo.WasPushedDuringImpactSystem = false;

		PhysicsTime currentTime = Environment.CurrentTime;

		OldSyncInfo.RotationSpeed.Set(in RotationSpeed);
		OldSyncInfo.RotationWorldFromCoreNextPsi = RotationWorldFromCoreNextPsi;

		FloatQuaternion stepRotation = default; stepRotation.SetInverseProduct(in RotationWorldFromCoreLastPsi, in RotationWorldFromCoreNextPsi);
		CalculateRotationAt(currentTime, ref RotationWorldFromCoreNextPsi);
		RotationWorldFromCoreNextPsi.GetRotationMatrix(ref WorldFromCoreLastPsi);
		CalculatePositionAt(currentTime, ref WorldFromCoreLastPsi.Translation);

		if (!this.RotationInertiasAreEqual)
		{
			float angleToSpeedFactor = 2.0f * InverseDeltaTime;
			RotationSpeed.Set(angleToSpeedFactor * MathF.Asin(stepRotation.X),
				angleToSpeedFactor * MathF.Asin(stepRotation.Y),
				angleToSpeedFactor * MathF.Asin(stepRotation.Z));
		}
	}

	public void UndoSynchronizeRotationZ()
	{
		RotationSpeed.Set(in RequiredOldSyncInfo.RotationSpeed);
		RotationWorldFromCoreNextPsi = RequiredOldSyncInfo.RotationWorldFromCoreNextPsi;
		OldSyncInfo = null;
	}

	public void RecalculateDerivedValues()
	{
		ref FloatPoint inverseInertia = ref InverseRotationInertia;

		ref readonly FloatPoint rotationInertia = ref RotationInertia;

		inverseInertia.Set(1.0f / rotationInertia.Coordinates[0], 1.0f / rotationInertia.Coordinates[1], 1.0f / rotationInertia.Coordinates[2]);
		inverseInertia.HesseValue = 1.0f / Mass;

		FloatPoint inverseInertiaDifferences = new FloatPoint(inverseInertia.Coordinates[1] - inverseInertia.Coordinates[2],
			inverseInertia.Coordinates[2] - inverseInertia.Coordinates[0],
			inverseInertia.Coordinates[0] - inverseInertia.Coordinates[1]);

		float squaredDifference = inverseInertiaDifferences.SquaredLength();
		float squaredInverseInertia = inverseInertia.SquaredLength();
		const float Tolerance = 0.1f;
		if (squaredDifference < squaredInverseInertia * (Tolerance * Tolerance))
		{
			RotationInertiasAreEqual = true;
		}
		else
		{
			RotationInertiasAreEqual = false;
		}

		InverseObjectDiameter = 0.5f / UpperLimitRadius;
	}

	public void TransformPsiMatricesCore(in TransformMatrix coreTransform)
	{
		WorldFromCoreLastPsi.MultiplyTransform(in coreTransform, ref WorldFromCoreLastPsi);
		PositionWorldFromCoreLastPsi.Set(in WorldFromCoreLastPsi.Translation);
		RotationWorldFromCoreLastPsi.SetFromMatrix(in WorldFromCoreLastPsi);
		RotationWorldFromCoreNextPsi = RotationWorldFromCoreLastPsi;
	}

	[MemberNotNull(nameof(Environment), nameof(SimulationUnitOfCore))]
	protected void Initialize(RealObject realObject)
	{
		FastPilingAllowed = false;
		PhysicallyUnmovable = false;
		IsInReviveList = false;
		RotationInertiasAreEqual = false;
		UpperLimitRadius = 0.0f;
		MaxSurfaceDeviation = 0.0f;
		RotationInertia = default;
		RotationSpeedDampFactor = default;
		InverseRotationInertia = default;
		SpeedDampFactor = 0.0f;
		InverseObjectDiameter = 0.0f;
		Objects = new(1);
		FrictionInfo = default;
		MovementState = MovementType.None;
		TemporarilyUnmovable = false;
		TimeOfLastPsi = default;
		InverseDeltaTime = 0.0f;
		RotationSpeedChange = default;
		SpeedChange = default;
		RotationSpeed = default;
		Speed = default;
		PositionWorldFromCoreLastPsi = default;
		DeltaWorldFromCorePsis = default;
		RotationWorldFromCoreLastPsi = default;
		RotationWorldFromCoreNextPsi = default;
		WorldFromCoreLastPsi = default;
		RotationAxisWorldSpace = default;
		CurrentSpeed = 0.0f;
		AbsoluteOmega = 0.0f;
		MaxSurfaceRotationSpeed = 0.0f;
		SerialNumber = 0;
		ControllersOfCore = new List<IController>();
		TimeOfCalmReference = default;
		RotationWorldFromCoreCalmReference = default;
		PositionWorldFromCoreCalmReference = default;
		UnionFindParent = null;
		OldSyncInfo = null;
		MinDistanceEventTimestamp = 0;

		Objects.Add(realObject);
		Environment = realObject.Environment;
		SerialNumber = Environment.NextSerialNumber();

		SimulationUnitOfCore = new SimulationUnit();
		SimulationUnitOfCore.AddCore(this);
		SimulationUnitOfCore.MovementType = MovementType.NotSimulated;
		this.AddCoreController(Environment.StandardGravityController);
		MovementState = MovementType.NotSimulated;
	}

	public Core(RealObject realObject, in FloatQuaternion worldFromObjectRotation, in FloatPoint position, bool physicallyUnmovable)
	{
		Initialize(realObject);
		PhysicallyUnmovable = physicallyUnmovable;

		Environment.SimulationUnitsManager.AddUnitToManager(SimulationUnitOfCore);

		RotationWorldFromCoreLastPsi = worldFromObjectRotation;
		RotationWorldFromCoreLastPsi.Normalize();
		RotationWorldFromCoreNextPsi = RotationWorldFromCoreLastPsi;
		PositionWorldFromCoreLastPsi.Set(in position);
		DeltaWorldFromCorePsis.SetToZero();

		RotationWorldFromCoreLastPsi.GetRotationMatrix(ref WorldFromCoreLastPsi);
		WorldFromCoreLastPsi.Translation.Set(in position);

		SetRadius(1000.0f, 1000.0f);
	}

	public void Delete()
	{
		this.Environment.RemoveReviveCore(this);

		if (this.PhysicallyUnmovable)
		{
			if (this.FrictionInfo.FrictionInfoHash != null)
			{
				this.FrictionInfo.FrictionInfoHash.Delete();
				this.FrictionInfo.FrictionInfoHash = null;
			}
		}
		else
		{
			int controllerIndex;
			IController controller;
			for (controllerIndex = ControllersOfCore.Count - 1; controllerIndex >= 0; controllerIndex--)
			{
				controller = ControllersOfCore[controllerIndex];
				controller.CoreIsGoingToBeDeletedEvent(this);
			}
		}
		if (this.SimulationUnitOfCore != null)
		{
			this.SimulationUnitOfCore.RemoveCore(this);
		}
	}

	private bool StayedNear(int reference, in FloatQuaternion rotation, float maxTranslation, float maxRotation) =>
		!(PositionWorldFromCoreLastPsi.SquaredDistanceTo(in PositionWorldFromCoreCalmReference[reference]) > maxTranslation * maxTranslation) &&
		!(rotation.EstimateSquaredAngleTo(in RotationWorldFromCoreCalmReference[reference]) * UpperLimitRadius * UpperLimitRadius > maxRotation * maxRotation);

	public MovementType CalculateMovementState(PhysicsTime psiTime)
	{
		if (StayedNear(0, in RotationWorldFromCoreNextPsi, MinimalTranslationSpeedPerPsiShort, MinimalRotationSpeedPerPsiShort))
		{
			return psiTime - TimeOfCalmReference[0] > FreezeCheckTime ? MovementType.Calm : MovementType.Slow;
		}
		RotationWorldFromCoreCalmReference[0].Set(in RotationWorldFromCoreNextPsi);
		PositionWorldFromCoreCalmReference[0].Set(in PositionWorldFromCoreLastPsi);
		this.TimeOfCalmReference[0] = psiTime.Time;

		if (StayedNear(1, in RotationWorldFromCoreLastPsi, MinimalTranslationSpeedPerPsiLong, MinimalRotationSpeedPerPsiLong))
		{
			return psiTime - TimeOfCalmReference[1] > ForcedCalmDownTime ? MovementType.Calm : MovementType.Moving;
		}

		RotationWorldFromCoreCalmReference[1].Set(in RotationWorldFromCoreLastPsi);
		PositionWorldFromCoreCalmReference[1].Set(in PositionWorldFromCoreLastPsi);
		this.TimeOfCalmReference[1] = psiTime.Time;

		return MovementType.Moving;
	}

	public void UpdateExactMinDistanceEventsOfCore()
	{
		this.MinDistanceEventTimestamp = Environment.MinDistanceEventTimestampReference;
		for (int objectIndex = Objects.Count - 1; objectIndex >= 0; objectIndex--)
		{
			RealObject realObject = this.Objects[objectIndex];
			realObject.UpdateExactMinDistanceEventsOfObject();
		}
	}

	public void SetMass(float newMass)
	{
		float factor = newMass / this.Mass;
		ref FloatPoint rotationInertia = ref RotationInertia;
		rotationInertia.Multiply(factor);
		rotationInertia.HesseValue = newMass;
		this.RecalculateDerivedValues();
	}

	public FrictionInfoForCore? GetFrictionInfo(FrictionSystem frictionSystem)
	{
		if (this.PhysicallyUnmovable)
		{
			FrictionHash? frictionHash = this.FrictionInfo.FrictionInfoHash;
			if (frictionHash != null)
			{
				return frictionHash.FindFrictionInfo(frictionSystem);
			}
			else
			{
				return null;
			}
		}
		else
		{
			FrictionInfoForCore? frictionInfo = this.FrictionInfo.MovableCoreFrictionInfo;
			if (frictionInfo != null)
			{
				if (frictionInfo.OwnerSystem == frictionSystem)
				{
					return frictionInfo;
				}
			}
			return null;
		}
	}

	public FrictionInfoForCore RequireFrictionInfo(FrictionSystem frictionSystem) =>
		GetFrictionInfo(frictionSystem) ?? throw new InvalidOperationException("The core is not in the friction system.");

	public FrictionInfoForCore? GetMovableCoreFrictionInfo() => this.FrictionInfo.MovableCoreFrictionInfo;

	public void AddFrictionInfo(FrictionInfoForCore frictionInfo)
	{
		if (this.PhysicallyUnmovable)
		{
			if (this.FrictionInfo.FrictionInfoHash == null)
			{
				this.FrictionInfo.FrictionInfoHash = new FrictionHash(2);
			}
			this.FrictionInfo.FrictionInfoHash.AddFrictionInfo(frictionInfo);
		}
		else
		{
			this.FrictionInfo.MovableCoreFrictionInfo = frictionInfo;
		}
	}

	public void UnlinkFrictionInfo(FrictionInfoForCore frictionInfo)
	{
		if (this.PhysicallyUnmovable)
		{
			FrictionHash? frictionHash = this.FrictionInfo.FrictionInfoHash;
			Debug.Assert(frictionHash != null);
			frictionHash.RemoveFrictionInfo(frictionInfo);
		}
		else
		{
			this.FrictionInfo.MovableCoreFrictionInfo = null;
		}
	}

	public void DeleteFrictionInfo(FrictionInfoForCore frictionInfo) => UnlinkFrictionInfo(frictionInfo);

	public void EnsureCoreToBeInSimulation()
	{
		if (this.PhysicallyUnmovable)
		{
			return;
		}

		if (this.MovementState == MovementType.NotSimulated)
		{
			PhysicsEnvironment environment = this.Environment;
			this.SimulationUnitOfCore.ReviveForSimulation(environment);
		}
		else
		{
			this.SimulationUnitOfCore.EnsureCoresMovement();
		}
	}

	public void EnsureAllCoreObjectsInSimulation()
	{
		for (int objectIndex = Objects.Count - 1; objectIndex >= 0; objectIndex--)
		{
			RealObject realObject = this.Objects[objectIndex];
			realObject.EnsureInSimulation();
		}
	}

	public Core UnionFindGetFather()
	{
		Core? current = this;
		Core root = current;
		while (current != null)
		{
			root = current;
			current = current.UnionFindParent;
		}
		return root;
	}

	public bool GrowFrictionSystem()
	{
		bool grewNewContactPoint = false;

		Core startCore = this;
		int objectIndex;
		for (objectIndex = Objects.Count - 1; objectIndex >= 0; objectIndex--)
		{
			RealObject realObject = this.Objects[objectIndex];

			RealSynapse? synapse, nextSynapse;
			for (synapse = realObject.ExactSynapses; synapse != null; synapse = nextSynapse)
			{
				nextSynapse = synapse.GetNext();
				MinDistance minDistance = synapse.GetMinDistance();

				if (minDistance.Function != MinDistanceFunction.Collision)
				{
					continue;
				}

				float distance;

				Core otherCore = minDistance.GetSynapse(0).LinkedObject.PhysicalCore;
				if (otherCore == startCore)
				{
					otherCore = minDistance.GetSynapse(1).LinkedObject.PhysicalCore;
				}
				if (otherCore.PhysicallyUnmovable)
				{
					if (this.PhysicallyUnmovable)
					{
						minDistance.Delete();
					}
					continue;
				}

				FrictionInfoForCore? frictionInfo = otherCore.GetMovableCoreFrictionInfo();
				if (frictionInfo != null)
				{
					continue;
				}

				minDistance.RecalculateMinDistance();
				if (minDistance.RecalculationResult != MinDistanceRecalculationResult.Success)
				{
					continue;
				}

				distance = minDistance.Length;

				if (distance < MinDistanceSettings.Instance.MaxDistanceForFriction)
				{
					FrictionSystem? affectedFrictionSystem = null;
					bool hasNewContactPoint = false;
					minDistance.TryToGenerateManagedFriction(ref affectedFrictionSystem, ref hasNewContactPoint, this.SimulationUnitOfCore, true);
					if (hasNewContactPoint)
					{
						grewNewContactPoint = true;
						otherCore.ResetFreezeCheckValues();
					}
				}
			}
		}

		return grewNewContactPoint;
	}

	public void RemoveCoreController(IController controller)
	{
		ControllersOfCore.RemoveLast(controller);
		this.SimulationUnitOfCore.RemoveControllerOfCore(this, controller);
	}

	public void AddCoreController(IController controller)
	{
		ControllersOfCore.Add(controller);
		SimulationUnitOfCore.AddControllerOfCore(this, controller);
	}
}
