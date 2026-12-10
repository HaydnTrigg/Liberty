using Liberty.Engine.Mathematics;
using static Liberty.Physics.PhysicsMath;

namespace Liberty.Physics;

public sealed class PhysicsController : IVP_Controller_Dependent
{
	private readonly IVP_U_Vector<IVP_Core> cores = new();
	private readonly object? user;

	public PhysicsController(object? user)
	{
		this.user = user;
	}


	public void core_is_going_to_be_deleted_event(IVP_Core core)
	{
		Unregister();
	}

	public IVP_U_Vector<IVP_Core> get_associated_controlled_cores()
	{
		return cores;
	}

	public IVP_CONTROLLER_PRIORITY get_controller_priority()
	{
		return IVP_CP_ACTUATOR;
	}

	public void do_simulation_controller(IVP_Event_Sim e, IVP_U_Vector<IVP_Core> core_list)
	{
		PhysicsCallbacks.ControllerStep(user, e.delta_time);
	}

	public void Unregister()
	{
		if (cores.len() > 0)
		{
			IVP_Controller_Manager.remove_controller_from_environment(this, IVP_TRUE);
			cores.clear();
		}
	}

	public void Destroy()
	{
		Unregister();
	}

	public void Register(PhysicsBody body)
	{
		IVP_Core core = body.@object.get_core();
		cores.add(core);
		core.environment.get_controller_manager().announce_controller_to_environment(this);
		core.environment.get_controller_manager().ensure_controller_in_simulation(this);
	}

	public void Wakeup()
	{
		if (cores.len() != 0)
		{
			cores.element_at(0).environment.get_controller_manager().ensure_controller_in_simulation(this);
		}
	}

	public void Push(in Vector force, float time)
	{
		IVP_U_Float_Point p = default;
		ToIvp(ref p, force);
		cores.element_at(0).async_center_push_core_multiple_ws(in p, time);
	}

	public void Rotate(in Vector torque, float time)
	{
		IVP_U_Float_Point p = default;
		ToIvp(ref p, torque);
		cores.element_at(0).async_rot_push_core_multiple_ws(in p, time);
	}
}
