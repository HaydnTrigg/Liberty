using System;
using Liberty.Engine.Mathematics;
using Liberty.Physics.Controllers;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;
using System.Collections.Generic;

namespace Liberty.Physics.World;

public sealed class PhysicsController : IDependentController, IDisposable
{
	private readonly List<Core> _cores = new();
	private readonly IPhysicsControllerUser _user;

	public PhysicsController(IPhysicsControllerUser user) => _user = user;

	void IController.CoreIsGoingToBeDeletedEvent(Core core)
	{
		Unregister();
	}

	List<Core> IController.GetAssociatedControlledCores()
	{
		return _cores;
	}

	ControllerPriority IController.GetControllerPriority()
	{
		return ControllerPriority.Actuator;
	}

	void IController.DoSimulationController(SimulationEvent simulationEvent, List<Core> coreList)
	{
		_user.Simulate(simulationEvent.DeltaTime);
	}

	public void Unregister()
	{
		if (_cores.Count > 0)
		{
			ControllerManager.RemoveControllerFromEnvironment(this, true);
			_cores.Clear();
		}
	}

	public void Dispose() => Unregister();

	public void Register(PhysicsBody body)
	{
		Core core = body._realObject.PhysicalCore;
		_cores.Add(core);
		ControllerManager.AnnounceControllerToEnvironment(core.Environment, this);
		ControllerManager.EnsureControllerInSimulation(this);
	}

	public void Wakeup()
	{
		if (_cores.Count != 0)
		{
			ControllerManager.EnsureControllerInSimulation(this);
		}
	}

	public void Push(in Vector force, float time)
	{
		FloatPoint forceWorldSpace = force;
		_cores[0].AsyncCenterPushCoreMultipleWorld(in forceWorldSpace, time);
	}

	public void Rotate(in Vector torque, float time)
	{
		FloatPoint torqueWorldSpace = torque;
		_cores[0].AsyncRotationPushCoreMultipleWorld(in torqueWorldSpace, time);
	}
}
