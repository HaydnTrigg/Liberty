using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;
using Liberty.Physics.World;
using System.Collections.Generic;

namespace Liberty.Physics.Controllers;

internal abstract class GolemController : IIndependentController
{
	protected FloatPoint TargetPositionWorldSpace;
	protected FloatQuaternion TargetRotationWorldFromCore;
	protected FloatPoint MaxTranslationForce;
	protected FloatPoint MaxTorque;
	protected float ForceFactor;
	protected float DampFactor;
	protected float TorqueFactor;

	protected RealObject ControlledObject;
	protected Core ControlledCore;

	protected PhysicsTime TimeOfPrimePosition;
	protected FloatQuaternion PrimeOrientation;
	protected FloatPoint PrimePositionWorldSpace;
	protected FloatPoint VelocityWorldSpace;

	protected float MaxDeltaPosition;
	protected float MaxDeltaOrientation;

	public abstract ResultCode ResolveForProblem(GolemProblem problem);

	public ControllerPriority GetControllerPriority() => ControllerPriority.Motion;

	public GolemController(RealObject realObject, in PhysicsGolemParameters parameters)
	{
		TargetPositionWorldSpace.SetToZero();
		TargetRotationWorldFromCore.SetIdentity();

		MaxTranslationForce.Set(parameters.MaxForce);
		MaxTorque.Set(parameters.MaxTorque, parameters.MaxTorque, parameters.MaxTorque);
		ForceFactor = parameters.ForceFactor;
		DampFactor = parameters.DampFactor;
		TorqueFactor = parameters.TorqueFactor;

		ControlledCore = realObject.PhysicalCore;
		ControlledObject = realObject;
		ControlledCore.AddCoreController(this);

		MaxDeltaPosition = parameters.MaxDeltaPosition;
		MaxDeltaOrientation = parameters.MaxDeltaOrientation;

		PrimePositionWorldSpace.SetToZero();
		VelocityWorldSpace.SetToZero();
		PrimeOrientation.SetIdentity();
	}

	protected void BeamObjectToTargetPosition() =>
		ControlledObject.BeamObjectToNewPosition(in TargetRotationWorldFromCore, in TargetPositionWorldSpace, true);

	public virtual void DoSimulationController(SimulationEvent simulationEvent, List<Core> cores)
	{
		PhysicsTime currentTime = simulationEvent.Environment.CurrentTime;

		float timeSincePrimePosition = currentTime - TimeOfPrimePosition;
		TargetPositionWorldSpace.AddMultiple(in PrimePositionWorldSpace, in VelocityWorldSpace, timeSincePrimePosition);

		TargetRotationWorldFromCore = PrimeOrientation;

		ref readonly TransformMatrix worldFromCore = ref ControlledCore.WorldFromCoreLastPsi;
		ref readonly FloatPoint currentPositionWorldSpace = ref worldFromCore.Translation;

		FloatPoint deltaPosition = this.TargetPositionWorldSpace - currentPositionWorldSpace;

		if (!ControlledObject.Flags.ShiftCoreFromObjectIsZero)
		{
			FloatPoint coreToObjectShiftWorldSpace = default;
			worldFromCore.TransformVector(in ControlledObject.ShiftCoreFromObject, ref coreToObjectShiftWorldSpace);
			deltaPosition.Subtract(in coreToObjectShiftWorldSpace);
		}

		float squaredDistance = deltaPosition.SquaredLength();

		if (squaredDistance > MaxDeltaPosition * MaxDeltaPosition)
		{
			ResolveForProblem(GolemProblem.FarDistance);
			return;
		}

		deltaPosition.Multiply(this.ForceFactor);
		deltaPosition.AddMultiple(in VelocityWorldSpace, simulationEvent.DeltaTime * this.DampFactor);
		deltaPosition.AddMultiple(in ControlledCore.Speed, -simulationEvent.DeltaTime * this.DampFactor);

		float inverseDeltaTime = simulationEvent.InverseDeltaTime;
		float squaredInverseDeltaTime = simulationEvent.InverseDeltaTime * simulationEvent.InverseDeltaTime;
		for (int axis = 2; axis >= 0; axis--)
		{
			float axisForce = deltaPosition.Coordinates[axis] * ControlledCore.Mass * squaredInverseDeltaTime;
			if (MathF.Abs(axisForce) < MaxTranslationForce.Coordinates[axis]) continue;

			if (deltaPosition.Coordinates[axis] < 0)
			{
				deltaPosition.Coordinates[axis] = -MaxTranslationForce.Coordinates[axis] * ControlledCore.InverseMass * simulationEvent.DeltaTime * simulationEvent.DeltaTime;
			}
			else
			{
				deltaPosition.Coordinates[axis] = MaxTranslationForce.Coordinates[axis] * ControlledCore.InverseMass * simulationEvent.DeltaTime * simulationEvent.DeltaTime;
			}
		}
		ControlledCore.Speed.AddMultiple(in deltaPosition, inverseDeltaTime);

		FloatQuaternion targetRotationCoreFromWorld = default; targetRotationCoreFromWorld.SetUnitInverse(in TargetRotationWorldFromCore);
		FloatQuaternion deltaRotationCoreFromCore = default; deltaRotationCoreFromCore.SetProduct(in targetRotationCoreFromWorld, in ControlledCore.RotationWorldFromCoreNextPsi);

		FloatPoint deltaAnglesCoreSpace = default;
		deltaRotationCoreFromCore.GetAngles(ref deltaAnglesCoreSpace);

		if (deltaAnglesCoreSpace.SquaredLength() > MaxDeltaOrientation * MaxDeltaOrientation)
		{
			ResolveForProblem(GolemProblem.BigAngle);
			return;
		}

		if (TargetRotationWorldFromCore.DotProduct(in ControlledCore.RotationWorldFromCoreNextPsi) < 0)
		{
			deltaAnglesCoreSpace.Multiply(this.TorqueFactor * inverseDeltaTime);
		}
		else
		{
			deltaAnglesCoreSpace.Multiply(-this.TorqueFactor * inverseDeltaTime);
		}

		FloatPoint rotationSpeedChangeCoreSpace = deltaAnglesCoreSpace + ControlledCore.RotationSpeed * -this.DampFactor;

		for (int axis = 2; axis >= 0; --axis)
		{
			float rotationForce = rotationSpeedChangeCoreSpace.Coordinates[axis] * inverseDeltaTime * ControlledCore.RotationInertia.Coordinates[axis];
			if (MathF.Abs(rotationForce) < MaxTorque.Coordinates[axis]) continue;

			if (rotationForce < 0)
			{
				rotationSpeedChangeCoreSpace.Coordinates[axis] = -MaxTorque.Coordinates[axis] * ControlledCore.InverseRotationInertia.Coordinates[axis] * simulationEvent.DeltaTime;
			}
			else
			{
				rotationSpeedChangeCoreSpace.Coordinates[axis] = MaxTorque.Coordinates[axis] * ControlledCore.InverseRotationInertia.Coordinates[axis] * simulationEvent.DeltaTime;
			}
		}
		ControlledCore.RotationSpeed.Add(in rotationSpeedChangeCoreSpace);
	}

	public void SetPrimePosition(in FloatPoint position, in FloatPoint velocity, in PhysicsTime time)
	{
		TimeOfPrimePosition = time;
		PrimePositionWorldSpace.Set(in position);
		VelocityWorldSpace.Set(in velocity);
		ControlledCore.EnsureCoreInSimulationDelayed();
	}

	public void SetPrimeOrientation(in FloatQuaternion orientation)
	{
		PrimeOrientation = orientation;
		ControlledCore.EnsureCoreInSimulationDelayed();
	}

	public void CoreIsGoingToBeDeletedEvent(Core core) => Delete();

	public void Delete() => ControlledCore.RemoveCoreController(this);
}
