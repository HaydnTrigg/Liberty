using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Controllers;

internal class MotionController : IIndependentController
{
	protected FloatPoint TargetPositionWorldSpace;
	protected FloatQuaternion TargetRotationWorldFromCore;
	protected FloatPoint MaxTranslationForce;
	protected FloatPoint MaxTorque;
	protected float ForceFactor;
	protected float DampFactor;
	protected float TorqueFactor;
	protected float AngularDampFactor;

	protected PhysicsEnvironment Environment;
	protected RealObject ControlledObject;
	protected Core ControlledCore;

	public virtual ControllerPriority GetControllerPriority() { return ControllerPriority.Motion; }

	public MotionController(RealObject realObject, MotionControllerTemplate motionTemplate)
	{
		this.TargetPositionWorldSpace.SetToZero();
		this.TargetRotationWorldFromCore.SetIdentity();

		MaxTranslationForce.Set(in motionTemplate.MaxTranslationForce);
		MaxTorque.Set(motionTemplate.MaxTorque, motionTemplate.MaxTorque, motionTemplate.MaxTorque);
		ForceFactor = motionTemplate.ForceFactor;
		DampFactor = motionTemplate.DampFactor;

		TorqueFactor = motionTemplate.TorqueFactor;
		AngularDampFactor = motionTemplate.AngularDampFactor;

		this.Environment = realObject.GetEnvironment();
		this.ControlledCore = realObject.GetCore();
		this.ControlledObject = realObject;
		ControllerManager.AddControllerToCore(this, ControlledCore);
	}

	public virtual void DoSimulationController(SimulationEvent simulationEvent, VectorList<Core> coreList)
	{
		ref readonly TransformMatrix worldFromCore = ref ControlledCore.GetWorldFromCorePsi();
		ref readonly FloatPoint currentPositionWorldSpace = ref worldFromCore.GetPosition();

		FloatPoint deltaPosition = default; deltaPosition.SubtractAndMultiply(in this.TargetPositionWorldSpace, in currentPositionWorldSpace, this.ForceFactor);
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

			if (TargetRotationWorldFromCore.DotProduct(in ControlledCore.RotationWorldFromCoreNextPsi) < 0)
			{
				deltaAnglesCoreSpace.Multiply(this.TorqueFactor * inverseDeltaTime);
			}
			else
			{
				deltaAnglesCoreSpace.Multiply(-this.TorqueFactor * inverseDeltaTime);
			}

			FloatPoint rotationSpeedChangeCoreSpace = default;
			rotationSpeedChangeCoreSpace.AddMultiple(in deltaAnglesCoreSpace, in ControlledCore.RotationSpeed, -this.AngularDampFactor);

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

	public virtual void CoreIsGoingToBeDeletedEvent(Core core)
	{
		Delete();
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		ControllerManager.RemoveControllerFromCore(this, ControlledCore);
	}
}
