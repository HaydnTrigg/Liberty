using System;
using System.Diagnostics;
using Liberty.Engine.Mathematics;
using Liberty.Physics.Controllers;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.World;

public sealed class PhysicsGolem : IDisposable
{
	private readonly Controller _controller;

	internal PhysicsGolem(PhysicsBody body, in PhysicsGolemParameters parameters, IPhysicsGolemUser? user) =>
		_controller = new Controller(body._realObject, parameters, user);

	public void Dispose() => _controller.Delete();

	public void SetTarget(in Vector position, in Vector velocity, in Quaternion orientation) =>
		_controller.SetTarget(in position, in velocity, in orientation);

	public void Wake() => _controller.Wake();

	private sealed class Controller : GolemController
	{
		private readonly IPhysicsGolemUser? _user;
		private readonly bool _remote;

		public Controller(RealObject realObject, in PhysicsGolemParameters parameters, IPhysicsGolemUser? user) : base(realObject, parameters)
		{
			_user = user;
			_remote = parameters.Remote;
		}

		public override void DoSimulationController(SimulationEvent simulationEvent, List<Core> cores)
		{
			if (!_remote)
			{
				base.DoSimulationController(simulationEvent, cores);
				return;
			}

			ControlledCore.EnsureCoreInSimulationDelayed();
			Debug.Assert(_user != null);
			_user.Predict(simulationEvent.DeltaTime, out Vector position, out Vector velocity, out Quaternion orientation);

			TargetPositionWorldSpace.Set(position);
			FloatPoint physicsVelocity = velocity;
			VelocityWorldSpace = physicsVelocity;
			TargetRotationWorldFromCore = orientation;

			BeamObjectToTargetPosition();
		}

		public override ResultCode ResolveForProblem(GolemProblem problem)
		{
			if (!_remote)
			{
				BeamObjectToTargetPosition();
				return ResultCode.Fault;
			}

			ControlledCore.EnsureCoreInSimulationDelayed();
			if (problem == GolemProblem.FarDistance || problem == GolemProblem.BigAngle)
			{
				BeamObjectToTargetPosition();
			}
			return ResultCode.Fault;
		}

		public void SetTarget(in Vector position, in Vector velocity, in Quaternion orientation)
		{
			PhysicsTime currentTime = ControlledCore.Environment.CurrentTime;
			FloatPoint physicsPosition = position;
			FloatQuaternion physicsOrientation = orientation;
			FloatPoint physicsVelocity = velocity;
			SetPrimePosition(in physicsPosition, in physicsVelocity, in currentTime);
			SetPrimeOrientation(in physicsOrientation);
		}

		public void Wake() => ControlledCore.EnsureCoreInSimulationDelayed();
	}
}
