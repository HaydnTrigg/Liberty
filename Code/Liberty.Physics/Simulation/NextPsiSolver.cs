using System;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;
using Liberty.Platform;

namespace Liberty.Physics.Simulation;

internal class NextPsiSolver
{
	private Core _core;

	public NextPsiSolver(Core core) { _core = core; }

	private void CalculateStepRotation(float deltaSimulationTime, ref FloatQuaternion stepRotation)
	{
		Core core = _core;

		if (core.RotationInertiasAreEqual || core.Environment.GetEnvironmentState() == EnvironmentState.AnyTime)
		{
			stepRotation.SetFromScaledAnglesWithClip(in core.RotationSpeed, deltaSimulationTime);
			return;
		}

		const float MaxAngle = 5.0f * 6.0f / 360.0f;
		const float SquaredMaxAngle = MaxAngle * MaxAngle;

		float squaredRotationSpeed = core.RotationSpeed.SquaredLength();
		float substepTime = deltaSimulationTime;
		float squaredAngle = squaredRotationSpeed * substepTime * substepTime;

		int substepCount = 1;
		{
			if (squaredAngle > 4.0f * SquaredMaxAngle)
			{
				substepCount = 1 + FloatConversion.FloatToInt(MathF.Sqrt(squaredAngle / SquaredMaxAngle));
				substepTime /= (float)(substepCount);
			}
		}

		stepRotation.SetFromScaledAnglesVeryFast(in core.RotationSpeed, substepTime);

		ref readonly FloatPoint rotationInertia = ref core.GetRotationInertia();
		ref readonly FloatPoint inverseRotationInertia = ref core.GetInverseRotationInertia();

		FloatPoint eulerCoefficients = new FloatPoint(
			(rotationInertia.Coordinates[1] - rotationInertia.Coordinates[2]) * inverseRotationInertia.Coordinates[0],
			(rotationInertia.Coordinates[2] - rotationInertia.Coordinates[0]) * inverseRotationInertia.Coordinates[1],
			(rotationInertia.Coordinates[0] - rotationInertia.Coordinates[1]) * inverseRotationInertia.Coordinates[2]);
		for (int substep = 1; ; substep++)
		{
			FloatPoint gyroscopicAcceleration = default;
			gyroscopicAcceleration.Set(core.RotationSpeed.Coordinates[1] * core.RotationSpeed.Coordinates[2] * eulerCoefficients.Coordinates[0],
				core.RotationSpeed.Coordinates[2] * core.RotationSpeed.Coordinates[0] * eulerCoefficients.Coordinates[1],
				core.RotationSpeed.Coordinates[0] * core.RotationSpeed.Coordinates[1] * eulerCoefficients.Coordinates[2]);

			core.RotationSpeed.AddMultiple(in gyroscopicAcceleration, substepTime);
			if (substep >= substepCount) break;
			FloatQuaternion substepRotation = default;
			substepRotation.SetFromScaledAnglesVeryFast(in core.RotationSpeed, substepTime);
			stepRotation.SetProduct(in substepRotation, in stepRotation);
		}
	}

	public void CalculateNextPsiMatrix(SimulationEvent simulationEvent, VectorList<HullManagerBase> activeHullManagersOut)
	{
		_core.ClipVelocity(ref _core.Speed, ref _core.RotationSpeed);

		_core.CurrentSpeed = _core.Speed.Length();
		float simulationDeltaTime = simulationEvent.DeltaTime;
		_core.InverseDeltaTime = simulationEvent.InverseDeltaTime;

		FloatQuaternion stepRotation = default;
		this.CalculateStepRotation(simulationDeltaTime, ref stepRotation);

		{
			float timeSinceLastPsi = _core.Environment.GetCurrentTime() - _core.TimeOfLastPsi;
			_core.TimeOfLastPsi = _core.Environment.GetCurrentTime();
			_core.PositionWorldFromCoreLastPsi.AddMultiple(in _core.DeltaWorldFromCorePsis, timeSinceLastPsi);
			_core.DeltaWorldFromCorePsis.Set(in _core.Speed);

			_core.RotationWorldFromCoreLastPsi = _core.RotationWorldFromCoreNextPsi;
			_core.RotationWorldFromCoreNextPsi.SetProduct(in _core.RotationWorldFromCoreNextPsi, in stepRotation);
			_core.RotationWorldFromCoreNextPsi.FastNormalize();
		}

		CalculatePsiRotationAxis(in stepRotation);

		float maxSurfaceSpeed = _core.MaxSurfaceRotationSpeed + _core.CurrentSpeed;
		for (int objectIndex = _core.Objects.Count() - 1; objectIndex >= 0; objectIndex--)
		{
			RealObject realObject = _core.Objects.ElementAt(objectIndex);
			HullManager hullManager = realObject.GetHullManager();
			hullManager.IncreaseHull(simulationEvent.Environment.GetCurrentTime(), simulationEvent.DeltaTime, maxSurfaceSpeed, _core.CurrentSpeed);
			if (hullManager.AreEventsInHull())
			{
				activeHullManagersOut.Add(hullManager);
			}
		}
	}

	private void CalculatePsiRotationAxis(in FloatQuaternion stepRotation)
	{
		float squaredLength = stepRotation.X * stepRotation.X +
			stepRotation.Y * stepRotation.Y +
			stepRotation.Z * stepRotation.Z;
		if (squaredLength > NumericLimits.DoubleEpsilon)
		{
			float inverseLength = FloatMath.InverseSqrt(squaredLength);
			float halfRotationAngle;
			halfRotationAngle = FloatMath.AsinUpperBound(squaredLength * inverseLength);
			_core.AbsoluteOmega = 2.0f * halfRotationAngle * _core.InverseDeltaTime;

			FloatPoint rotationAxisWorld = default;
			FloatPoint rotationAxisCore = new FloatPoint(stepRotation.X, stepRotation.Y, stepRotation.Z);
			_core.WorldFromCoreLastPsi.TransformVector(in rotationAxisCore, ref rotationAxisWorld);
			_core.RotationAxisWorldSpace.SetMultiple(in rotationAxisWorld, inverseLength);
		}
		else
		{
			_core.AbsoluteOmega = 0.0f;
			_core.RotationAxisWorldSpace.Set(1.0f, 0.0f, 0.0f);
		}
		_core.MaxSurfaceRotationSpeed = _core.MaxSurfaceDeviation * _core.AbsoluteOmega;
	}

	public void SetTransformation(in FloatQuaternion rotation, in FloatPoint position, bool optimizeForRepeatedCalls)
	{
		PhysicsEnvironment environment = _core.GetEnvironment();
		PhysicsTime currentTime = environment.GetCurrentTime();

		environment.SetCurrentTime(currentTime);

		float simulationDeltaTime = currentTime - _core.TimeOfLastPsi;

		if (simulationDeltaTime >= environment.GetDeltaPsiTime())
		{
			_core.InverseDeltaTime = 1.0f / simulationDeltaTime;
		}
		else
		{
			simulationDeltaTime = environment.GetDeltaPsiTime();
			_core.InverseDeltaTime = environment.GetInverseDeltaPsiTime();
		}

		float displacementLength;

		_core.TimeOfLastPsi = currentTime;

		_core.RotationWorldFromCoreNextPsi = rotation;

		FloatQuaternion stepRotation = default;
		stepRotation.SetInverseProduct(in _core.RotationWorldFromCoreLastPsi, in _core.RotationWorldFromCoreNextPsi);
		_core.RotationWorldFromCoreLastPsi = rotation;

		_core.TimeOfLastPsi = environment.GetOldTimeOfLastPsi();

		FloatPoint displacement = default;
		displacement.Subtract(in position, in _core.PositionWorldFromCoreLastPsi);
		displacementLength = displacement.Length();
		_core.PositionWorldFromCoreLastPsi.Set(in position);
		_core.DeltaWorldFromCorePsis.SetToZero();
		_core.Speed.SetToZero();

		_core.WorldFromCoreLastPsi.Translation.Set(in position);
		rotation.GetRotationMatrix(ref _core.WorldFromCoreLastPsi);

		if (optimizeForRepeatedCalls)
		{
			_core.CurrentSpeed = displacementLength * _core.InverseDeltaTime;
			this.CalculatePsiRotationAxis(in stepRotation);
		}
		else
		{
			_core.CurrentSpeed = 0.0f;
			stepRotation.SetIdentity();
			this.CalculatePsiRotationAxis(in stepRotation);
		}

		float hullJump = _core.MaxSurfaceDeviation * _core.MaxSurfaceRotationSpeed * simulationDeltaTime + displacementLength;

		for (int objectIndex = _core.Objects.Count() - 1; objectIndex >= 0; objectIndex--)
		{
			RealObject realObject = _core.Objects.ElementAt(objectIndex);

			HullManager hullManager = realObject.GetHullManager();
			hullManager.JumpAddHull(hullJump, displacementLength);

			if (!realObject.GetMovementState().IsSimulated())
			{
				ObjectCacheManager.InvalidCacheObject(realObject);
				realObject.RecalculateExactMinDistancesOfObject();
				realObject.RecalculateInvalidMinDistancesOfObject();
			}

			if (!optimizeForRepeatedCalls)
			{
				environment.GetMinDistanceManager().RecheckOctreeElement(realObject);
			}

			hullManager.CheckHullSynapses();
			hullManager.CheckForReset();
		}

		_core.CurrentSpeed = 0.0f;
		_core.AbsoluteOmega = 0.0f;
		_core.MaxSurfaceRotationSpeed = 0.0f;
	}

	public static void CalculateAllNextPsiMatrices(PhysicsEnvironment environment, VectorList<Core> coresNeedingNextPsi, VectorList<HullManagerBase> activeHullsOut)
	{
		SimulationEvent simulationEvent = new SimulationEvent(environment, environment.GetDeltaPsiTime());
		for (int coreIndex = coresNeedingNextPsi.Count() - 1; coreIndex >= 0; coreIndex--)
		{
			Core core = coresNeedingNextPsi.ElementAt(coreIndex);
			NextPsiSolver solver = new NextPsiSolver(core);
			solver.CalculateNextPsiMatrix(simulationEvent, activeHullsOut);
		}
	}

	public static void CommitAllHullManagers(VectorList<HullManagerBase> activeHullManagers)
	{
		for (int managerIndex = activeHullManagers.Count() - 1; managerIndex >= 0; managerIndex--)
		{
			HullManager hullManager = (HullManager)activeHullManagers.ElementAt(managerIndex);
			hullManager.CheckHullSynapses();
			hullManager.CheckForReset();
		}
	}
}
