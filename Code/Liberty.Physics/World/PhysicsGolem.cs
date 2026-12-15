using System.Diagnostics;
using Liberty.Engine.Mathematics;
using Liberty.Physics.Controllers;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.World;

public sealed class PhysicsGolem
{
	private readonly Controller _controller;

	private PhysicsGolem(Controller controller)
	{
		_controller = controller;
	}

	public static PhysicsGolem Create(PhysicsBody body, in PhysicsGolemParameters parameters, IPhysicsGolemUser? user)
	{
		GolemControllerTemplate golemTemplate = new();
		golemTemplate.ForceFactor = parameters.ForceFactor;
		golemTemplate.DampFactor = parameters.DampFactor;
		golemTemplate.TorqueFactor = parameters.TorqueFactor;
		golemTemplate.AngularDampFactor = parameters.AngularDampFactor;
		golemTemplate.MaxTranslationForce.Set(parameters.MaxForce.X, parameters.MaxForce.Y, parameters.MaxForce.Z);
		golemTemplate.MaxTorque = parameters.MaxTorque;
		golemTemplate.MaxDeltaPosition = parameters.MaxDeltaPosition;
		golemTemplate.MaxDeltaOrientation = parameters.MaxDeltaOrientation;
		return new PhysicsGolem(new Controller(body._realObject, golemTemplate, user, parameters.Remote));
	}

	public void Destroy()
	{
		_controller.Delete();
	}

	public void SetTarget(in Vector position, in Vector velocity, in Quaternion orientation)
	{
		_controller.SetTarget(in position, in velocity, in orientation);
	}

	public void Wake()
	{
		_controller.Wake();
	}

	private sealed class Controller : GolemController
	{
		private readonly IPhysicsGolemUser? _user;
		private readonly bool _remote;

		public Controller(RealObject realObject, GolemControllerTemplate golemTemplate, IPhysicsGolemUser? user, bool remote) : base(realObject, golemTemplate)
		{
			_user = user;
			_remote = remote;
		}

		public override void DoSimulationController(SimulationEvent simulationEvent, VectorList<Core> cores)
		{
			if (!_remote)
			{
				base.DoSimulationController(simulationEvent, cores);
				return;
			}

			Environment.GetControllerManager().EnsureCoreInSimulation(ControlledCore);
			Debug.Assert(_user != null);
			_user.Predict(simulationEvent.DeltaTime, out Vector position, out Vector velocity, out Quaternion orientation);

			PhysicsMath.ToPhysics(ref TargetPositionWorldSpace, position);
			FloatPoint physicsVelocity = default;
			PhysicsMath.ToPhysics(ref physicsVelocity, velocity);
			VelocityWorldSpace = physicsVelocity;
			PhysicsMath.ToPhysics(ref TargetRotationWorldFromCore, orientation);

			BeamObjectToTargetPosition();
		}

		public override ResultCode ResolveForProblem(GolemProblem problem)
		{
			if (!_remote)
			{
				BeamObjectToTargetPosition();
				return ResultCode.Fault;
			}

			Environment.GetControllerManager().EnsureCoreInSimulation(ControlledCore);
			if (problem == GolemProblem.FarDistance || problem == GolemProblem.BigAngle)
			{
				BeamObjectToTargetPosition();
			}
			return ResultCode.Fault;
		}

		public void SetTarget(in Vector position, in Vector velocity, in Quaternion orientation)
		{
			PhysicsTime currentTime = Environment.GetCurrentTime();
			FloatPoint physicsPosition = default;
			PhysicsMath.ToPhysics(ref physicsPosition, position);
			FloatQuaternion physicsOrientation = default;
			PhysicsMath.ToPhysics(ref physicsOrientation, orientation);
			FloatPoint physicsVelocity = default;
			PhysicsMath.ToPhysics(ref physicsVelocity, velocity);
			SetPrimePosition(in physicsPosition, in physicsVelocity, in currentTime);
			SetPrimeOrientation(in physicsOrientation);
		}

		public void Wake()
		{
			Environment.GetControllerManager().EnsureCoreInSimulation(ControlledCore);
		}
	}
}
