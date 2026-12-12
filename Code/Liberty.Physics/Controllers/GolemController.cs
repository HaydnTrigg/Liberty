using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Controllers;

internal abstract class GolemController : MotionController
{
	protected PhysicsTime TimeOfPrimePosition;
	protected FloatQuaternion PrimeOrientation;
	protected FloatPoint PrimePositionWorldSpace;
	protected FloatPoint VelocityWorldSpace;

	protected float MaxDeltaPosition;
	protected float MaxDeltaOrientation;

	public abstract ResultCode ResolveForProblem(GolemProblem problem);

	public GolemController(RealObject realObject, GolemControllerTemplate golemTemplate) : base(realObject, golemTemplate)
	{

		MaxDeltaPosition = golemTemplate.MaxDeltaPosition;
		MaxDeltaOrientation = golemTemplate.MaxDeltaOrientation;

		PrimePositionWorldSpace.SetToZero();
		VelocityWorldSpace.SetToZero();
		PrimeOrientation.SetIdentity();
	}

	protected void BeamObjectToTargetPosition()
	{
		ControlledObject.BeamObjectToNewPosition(in TargetRotationWorldFromCore, in TargetPositionWorldSpace, true);
	}

	public override void DoSimulationController(SimulationEvent simulationEvent, VectorList<Core> cores)
	{
		PhysicsTime currentTime = simulationEvent.Environment.GetCurrentTime();

		{
			float timeSincePrimePosition = currentTime - TimeOfPrimePosition;
			TargetPositionWorldSpace.AddMultiple(in PrimePositionWorldSpace, in VelocityWorldSpace, timeSincePrimePosition);
		}

		TargetRotationWorldFromCore = PrimeOrientation;

		ref readonly TransformMatrix worldFromCore = ref ControlledCore.GetWorldFromCorePsi();
		ref readonly FloatPoint currentPositionWorldSpace = ref worldFromCore.GetPosition();

		FloatPoint deltaPosition = default; deltaPosition.Subtract(in this.TargetPositionWorldSpace, in currentPositionWorldSpace);

		if (!ControlledObject.Flags.ShiftCoreFromObjectIsZero)
		{
			FloatPoint coreToObjectShiftWorldSpace = default;
			worldFromCore.TransformVector(in ControlledObject.GetShiftCoreFromObject(), ref coreToObjectShiftWorldSpace);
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
		{
			float squaredInverseDeltaTime = simulationEvent.InverseDeltaTime * simulationEvent.InverseDeltaTime;
			for (int axis = 2; axis >= 0; axis--)
			{
				float axisForce = deltaPosition.Coordinates[axis] * ControlledCore.GetMass() * squaredInverseDeltaTime;
				if (MathF.Abs(axisForce) < MaxTranslationForce.Coordinates[axis]) continue;

				if (deltaPosition.Coordinates[axis] < 0)
				{
					deltaPosition.Coordinates[axis] = -MaxTranslationForce.Coordinates[axis] * ControlledCore.GetInverseMass() * simulationEvent.DeltaTime * simulationEvent.DeltaTime;
				}
				else
				{
					deltaPosition.Coordinates[axis] = MaxTranslationForce.Coordinates[axis] * ControlledCore.GetInverseMass() * simulationEvent.DeltaTime * simulationEvent.DeltaTime;
				}
			}
			ControlledCore.Speed.AddMultiple(in deltaPosition, inverseDeltaTime);
		}

		{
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

			FloatPoint rotationSpeedChangeCoreSpace = default;
			rotationSpeedChangeCoreSpace.AddMultiple(in deltaAnglesCoreSpace, in ControlledCore.RotationSpeed, -this.DampFactor);

			for (int axis = 2; axis >= 0; --axis)
			{
				float rotationForce = rotationSpeedChangeCoreSpace.Coordinates[axis] * inverseDeltaTime * ControlledCore.GetRotationInertia().Coordinates[axis];
				if (MathF.Abs(rotationForce) < MaxTorque.Coordinates[axis]) continue;

				if (rotationForce < 0)
				{
					rotationSpeedChangeCoreSpace.Coordinates[axis] = -MaxTorque.Coordinates[axis] * ControlledCore.GetInverseRotationInertia().Coordinates[axis] * simulationEvent.DeltaTime;
				}
				else
				{
					rotationSpeedChangeCoreSpace.Coordinates[axis] = MaxTorque.Coordinates[axis] * ControlledCore.GetInverseRotationInertia().Coordinates[axis] * simulationEvent.DeltaTime;
				}
			}
			ControlledCore.RotationSpeed.Add(in rotationSpeedChangeCoreSpace);
		}
	}

	public void SetPrimePosition(in FloatPoint position, in FloatPoint velocity, in PhysicsTime time)
	{
		TimeOfPrimePosition = time;
		PrimePositionWorldSpace.Set(in position);
		VelocityWorldSpace.Set(in velocity);
		Environment.GetControllerManager().EnsureCoreInSimulation(ControlledCore);
	}

	public void SetPrimeOrientation(in FloatQuaternion orientation)
	{
		PrimeOrientation = orientation;
		Environment.GetControllerManager().EnsureCoreInSimulation(ControlledCore);
	}
}
