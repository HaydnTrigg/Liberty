using Liberty.Engine.Mathematics;
using static Liberty.Physics.PhysicsMath;

namespace Liberty.Physics;

public sealed class PhysicsGolem : IVP_Controller_Golem
{
	private readonly object? user;
	private readonly bool remote;

	private PhysicsGolem(IVP_Real_Object @object, IVP_Template_Controller_Golem templ, object? user, bool remote) : base(@object, templ)
	{
		this.user = user;
		this.remote = remote;
	}


	public static PhysicsGolem Create(PhysicsBody body, in PhysicsGolemParms parms, object? user)
	{
		IVP_Template_Controller_Golem templ = new();
		templ.force_factor = parms.Force;
		templ.damp_factor = parms.Damp;
		templ.torque_factor = parms.Torque;
		templ.angular_damp_factor = parms.AngularDamp;
		templ.max_translation_force.set(parms.MaxForce.X, parms.MaxForce.Y, parms.MaxForce.Z);
		templ.max_torque = parms.MaxTorque;
		templ.max_delta_position = parms.MaxDeltaPosition;
		templ.max_delta_orientation = parms.MaxDeltaOrientation;
		return new PhysicsGolem(body.@object, templ, user, parms.Remote);
	}

	public void Destroy()
	{
		Delete();
	}

	public override void do_simulation_controller(IVP_Event_Sim e, IVP_U_Vector<IVP_Core> cores)
	{
		if (!remote)
		{
			base.do_simulation_controller(e, cores);
			return;
		}

		l_environment.get_controller_manager().ensure_core_in_simulation(core);
		PhysicsCallbacks.RemotePredict(user, e.delta_time, out Vector position, out Vector velocity, out Quaternion orientation);

		ToIvp(ref target_pos_ws, position);
		IVP_U_Point ivp_velocity = default;
		ToIvp(ref ivp_velocity, velocity);
		velocity_ws = ivp_velocity;
		ToIvp(ref target_q_world_f_core, orientation);

		ref readonly IVP_U_Matrix m_world_f_core = ref core.get_m_world_f_core_PSI();
		IVP_U_Float_Point delta_position = default;
		delta_position.subtract(in target_pos_ws, in m_world_f_core.get_position());
		if (real_object.flags.shift_core_f_object_is_zero == IVP_FALSE)
		{
			IVP_U_Float_Point shift_cs_os_ws = default;
			m_world_f_core.vmult3(in real_object.get_shift_core_f_object(), ref shift_cs_os_ws);
			delta_position.subtract(in shift_cs_os_ws);
		}
		integrated_delta_position = integrated_delta_position * 0.9f + delta_position.quad_length();
		beam_object_to_target_position(e);
	}

	public override IVP_RETURN_TYPE resolve_for_problem(IVP_Event_Sim e, IVP_GOLEM_PROBLEM problem)
	{
		if (!remote)
		{
			beam_object_to_target_position(e);
			return IVP_FAULT;
		}

		l_environment.get_controller_manager().ensure_core_in_simulation(core);
		if (problem == IVP_GP_FAR_DISTANCE || problem == IVP_GP_BIG_ANGLE)
		{
			beam_object_to_target_position(e);
		}
		return IVP_FAULT;
	}

	public void SetTarget(in Vector position, in Vector velocity, in Quaternion orientation)
	{
		IVP_Time now = l_environment.get_current_time();
		IVP_U_Point ivp_position = default;
		ToIvp(ref ivp_position, position);
		IVP_U_Quat ivp_orientation = default;
		ToIvp(ref ivp_orientation, orientation);
		IVP_U_Float_Point ivp_velocity = default;
		ToIvp(ref ivp_velocity, velocity);
		set_prime_position(in ivp_position, in ivp_velocity, in now);
		set_prime_orientation(in ivp_orientation, in now);
	}

	public void Wake()
	{
		l_environment.get_controller_manager().ensure_core_in_simulation(core);
	}
}
