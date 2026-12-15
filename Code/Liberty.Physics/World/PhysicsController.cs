using Liberty.Engine.Mathematics;
using Liberty.Physics.Controllers;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.World;

public sealed class PhysicsController : IDependentController
{
	private readonly VectorList<Core> _cores = new();
	private readonly IPhysicsControllerUser _user;

	public PhysicsController(IPhysicsControllerUser user)
	{
		_user = user;
	}

	void IController.CoreIsGoingToBeDeletedEvent(Core core)
	{
		Unregister();
	}

	VectorList<Core> IController.GetAssociatedControlledCores()
	{
		return _cores;
	}

	ControllerPriority IController.GetControllerPriority()
	{
		return ControllerPriority.Actuator;
	}

	void IController.DoSimulationController(SimulationEvent simulationEvent, VectorList<Core> coreList)
	{
		_user.Simulate(simulationEvent.DeltaTime);
	}

	public void Unregister()
	{
		if (_cores.Count() > 0)
		{
			ControllerManager.RemoveControllerFromEnvironment(this, true);
			_cores.Clear();
		}
	}

	public void Destroy()
	{
		Unregister();
	}

	public void Register(PhysicsBody body)
	{
		Core core = body._realObject.GetCore();
		_cores.Add(core);
		core.Environment.GetControllerManager().AnnounceControllerToEnvironment(this);
		core.Environment.GetControllerManager().EnsureControllerInSimulation(this);
	}

	public void Wakeup()
	{
		if (_cores.Count() != 0)
		{
			_cores.ElementAt(0).Environment.GetControllerManager().EnsureControllerInSimulation(this);
		}
	}

	public void Push(in Vector force, float time)
	{
		FloatPoint forceWorldSpace = default;
		PhysicsMath.ToPhysics(ref forceWorldSpace, force);
		_cores.ElementAt(0).AsyncCenterPushCoreMultipleWorld(in forceWorldSpace, time);
	}

	public void Rotate(in Vector torque, float time)
	{
		FloatPoint torqueWorldSpace = default;
		PhysicsMath.ToPhysics(ref torqueWorldSpace, torque);
		_cores.ElementAt(0).AsyncRotationPushCoreMultipleWorld(in torqueWorldSpace, time);
	}
}
