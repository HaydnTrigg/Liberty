
using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public partial class IVP_Calc_Next_PSI_Solver
{
	private void calc_rotation_matrix(IVP_FLOAT delta_sim_time, ref IVP_U_Quat q_core_f_core)
	{
		IVP_Core pc = core;

		if (pc.rot_inertias_are_equal != IVP_FALSE || pc.environment.get_env_state() == IVP_ES_AT)
		{
			if (pc.car_wheel != null && (pc.max_surface_deviation == 0.0f))
			{
				throw ivp_fatal_error();
			}
			else
			{
				q_core_f_core.set_fast_multiple_with_clip(in pc.rot_speed, delta_sim_time);
			}

			return;
		}

		const IVP_DOUBLE max_angle = 5.0f * 6.0f / 360.0f;
		const IVP_DOUBLE qmax_angle = max_angle * max_angle;

		IVP_DOUBLE square_rot_speed = pc.rot_speed.quad_length();
		IVP_DOUBLE dt = delta_sim_time;
		IVP_DOUBLE qangle = square_rot_speed * dt * dt;

		int steps = 1;
		{
			if (qangle > 4.0f * qmax_angle)
			{
				steps = 1 + ToInt(IVP_Inline_Math.ivp_sqrtf(qangle / qmax_angle));
				dt /= (IVP_FLOAT)(steps);
			}
		}

		q_core_f_core.set_very_fast_multiple(in pc.rot_speed, dt);

		ref readonly IVP_U_Float_Point ri = ref pc.get_rot_inertia();
		ref readonly IVP_U_Float_Point iri = ref pc.get_inv_rot_inertia();

		IVP_U_Point diff_other_rot_inertia_div_this = new IVP_U_Point(
			(ri.k[1] - ri.k[2]) * iri.k[0],
			(ri.k[2] - ri.k[0]) * iri.k[1],
			(ri.k[0] - ri.k[1]) * iri.k[2]);
		for (int i = 1; ; i++)
		{
			IVP_U_Float_Point hp = default;
			hp.set(pc.rot_speed.k[1] * pc.rot_speed.k[2] * diff_other_rot_inertia_div_this.k[0],
				pc.rot_speed.k[2] * pc.rot_speed.k[0] * diff_other_rot_inertia_div_this.k[1],
				pc.rot_speed.k[0] * pc.rot_speed.k[1] * diff_other_rot_inertia_div_this.k[2]);

			pc.rot_speed.add_multiple(in hp, dt);
			if (i >= steps) break;
			IVP_U_Quat rot_matrix = default;
			rot_matrix.set_very_fast_multiple(in pc.rot_speed, dt);
			q_core_f_core.inline_set_mult_quat(in rot_matrix, in q_core_f_core);
		}
	}

	public void calc_next_PSI_matrix(IVP_Event_Sim event_sim, IVP_U_Vector<IVP_Hull_Manager_Base> active_hull_managers_out)
	{
		if (!(core.car_wheel != null && (core.max_surface_deviation == 0.0f)))
		{
			core.clip_velocity(ref core.speed, ref core.rot_speed);
		}

		core.current_speed = core.speed.real_length();
		IVP_FLOAT simulation_delta_time = event_sim.delta_time;
		core.i_delta_time = event_sim.i_delta_time;

		IVP_U_Quat q_core_f_core = default;
		this.calc_rotation_matrix(simulation_delta_time, ref q_core_f_core);

		{
			IVP_DOUBLE d_last_time = core.environment.get_current_time() - core.time_of_last_psi;
			core.time_of_last_psi = core.environment.get_current_time();
			core.pos_world_f_core_last_psi.add_multiple(in core.delta_world_f_core_psis, d_last_time);
			core.delta_world_f_core_psis.set(in core.speed);

			core.q_world_f_core_last_psi = core.q_world_f_core_next_psi;
			core.q_world_f_core_next_psi.inline_set_mult_quat(in core.q_world_f_core_next_psi, in q_core_f_core);
			core.q_world_f_core_next_psi.fast_normize_quat();
		}

		calc_psi_rotation_axis(in q_core_f_core);

		IVP_DOUBLE new_speed = core.max_surface_rot_speed + core.current_speed;
		for (int c = core.objects.len() - 1; c >= 0; c--)
		{
			IVP_Real_Object r_obj = core.objects.element_at(c);
			IVP_Hull_Manager h_manager = r_obj.get_hull_manager();
			h_manager.increase_hull_by_x(event_sim.environment.get_current_time(), event_sim.delta_time, new_speed, core.current_speed);
			if (h_manager.are_events_in_hull() != IVP_FALSE)
			{
				active_hull_managers_out.add(h_manager);
			}
		}
	}

	private void calc_psi_rotation_axis(in IVP_U_Quat q_core_f_core)
	{
		IVP_DOUBLE qlen = q_core_f_core.x * q_core_f_core.x +
			q_core_f_core.y * q_core_f_core.y +
			q_core_f_core.z * q_core_f_core.z;
		if (qlen > P_DOUBLE_EPS)
		{
			IVP_DOUBLE ilen = IVP_Fast_Math.isqrt(qlen, 3);
			IVP_FLOAT abs_angle;
			abs_angle = IVP_Inline_Math.upper_limit_asin(qlen * ilen);
			core.abs_omega = 2.0f * abs_angle * core.i_delta_time;

			IVP_U_Point rot_axis_ws = default;
			core.m_world_f_core_last_psi.inline_vmult3(in Unsafe.As<IVP_U_Quat, IVP_U_Point>(ref Unsafe.AsRef(in q_core_f_core)), ref rot_axis_ws);
			core.rotation_axis_world_space.set_multiple(in rot_axis_ws, ilen);
		}
		else
		{
			core.abs_omega = 0.0f;
			core.rotation_axis_world_space.set(1.0f, 0.0f, 0.0f);
		}
		core.max_surface_rot_speed = core.max_surface_deviation * core.abs_omega;
	}

	public void set_transformation(in IVP_U_Quat rotation, in IVP_U_Point position, IVP_BOOL optimize_for_repeated_calls)
	{
		IVP_Environment env = core.get_environment();
		IVP_Time current_time = env.get_current_time();

		env.set_current_time(current_time);

		IVP_FLOAT simulation_delta_time = current_time - core.time_of_last_psi;

		if (simulation_delta_time >= env.get_delta_PSI_time())
		{
			core.i_delta_time = 1.0f / simulation_delta_time;
		}
		else
		{
			simulation_delta_time = env.get_delta_PSI_time();
			core.i_delta_time = env.get_inv_delta_PSI_time();
		}

		IVP_FLOAT moved_distance_val;

		core.time_of_last_psi = current_time;

		core.q_world_f_core_next_psi = rotation;

		IVP_U_Quat q_core_f_core = default;
		q_core_f_core.set_invert_mult(in core.q_world_f_core_last_psi, in core.q_world_f_core_next_psi);
		core.q_world_f_core_last_psi = rotation;

		core.time_of_last_psi = env.get_old_time_of_last_PSI();

		IVP_U_Point moved_distance = default;
		moved_distance.subtract(in position, in core.pos_world_f_core_last_psi);
		moved_distance_val = moved_distance.real_length();
		core.pos_world_f_core_last_psi.set(in position);
		core.delta_world_f_core_psis.set_to_zero();
		core.speed.set_to_zero();

		core.m_world_f_core_last_psi.vv.set(in position);
		rotation.set_matrix(ref core.m_world_f_core_last_psi);

		if (optimize_for_repeated_calls != IVP_FALSE)
		{
			core.current_speed = moved_distance_val * core.i_delta_time;
			this.calc_psi_rotation_axis(in q_core_f_core);
		}
		else
		{
			core.current_speed = 0.0f;
			q_core_f_core.init();
			this.calc_psi_rotation_axis(in q_core_f_core);
		}

		IVP_DOUBLE diff = core.max_surface_deviation * core.max_surface_rot_speed * simulation_delta_time + moved_distance_val;

		for (int c = core.objects.len() - 1; c >= 0; c--)
		{
			IVP_Real_Object r_obj = core.objects.element_at(c);

			IVP_Hull_Manager h_manager = r_obj.get_hull_manager();
			h_manager.jump_add_hull(diff, moved_distance_val);

			if (!IVP_MTIS_SIMULATED(r_obj.get_movement_state()))
			{
				IVP_Cache_Object_Manager.invalid_cache_object(r_obj);
				r_obj.recalc_exact_mindists_of_object();
				r_obj.recalc_invalid_mindists_of_object();
			}

			if (optimize_for_repeated_calls == IVP_FALSE)
			{
				env.get_mindist_manager().recheck_ov_element(r_obj);
			}

			h_manager.check_hull_synapses();
			h_manager.check_for_reset();
		}

		core.current_speed = 0.0f;
		core.abs_omega = 0.0f;
		core.max_surface_rot_speed = 0.0f;
	}

	public static void commit_all_calc_next_PSI_matrix(IVP_Environment env, IVP_U_Vector<IVP_Core> cores_which_needs_calc_next_psi, IVP_U_Vector<IVP_Hull_Manager_Base> active_hulls_out)
	{
		IVP_Event_Sim es = new IVP_Event_Sim(env, env.get_delta_PSI_time());
		int i;
		for (i = cores_which_needs_calc_next_psi.len() - 1; i > 1; i--)
		{
			IVP_Core core = cores_which_needs_calc_next_psi.element_at(i);
			IVP_Calc_Next_PSI_Solver nps = new IVP_Calc_Next_PSI_Solver(core);
			nps.calc_next_PSI_matrix(es, active_hulls_out);
		}
		if (i == 1)
		{
			IVP_Core core = cores_which_needs_calc_next_psi.element_at(1);
			IVP_Calc_Next_PSI_Solver nps = new IVP_Calc_Next_PSI_Solver(core);
			nps.calc_next_PSI_matrix(es, active_hulls_out);
			i--;
		}
		if (i == 0)
		{
			IVP_Core core = cores_which_needs_calc_next_psi.element_at(0);
			IVP_Calc_Next_PSI_Solver nps = new IVP_Calc_Next_PSI_Solver(core);
			nps.calc_next_PSI_matrix(es, active_hulls_out);
		}
	}

	public static void commit_all_hull_managers(IVP_Environment env, IVP_U_Vector<IVP_Hull_Manager_Base> active_hull_managers)
	{
		int i;
		for (i = active_hull_managers.len() - 1; i > 1; i--)
		{
			IVP_Hull_Manager hm = (IVP_Hull_Manager)active_hull_managers.element_at(i);
			hm.check_hull_synapses();
			hm.check_for_reset();
		}
		if (i == 1)
		{
			IVP_Hull_Manager hm = (IVP_Hull_Manager)active_hull_managers.element_at(1);
			hm.check_hull_synapses();
			hm.check_for_reset();
			i--;
		}
		if (i == 0)
		{
			IVP_Hull_Manager hm = (IVP_Hull_Manager)active_hull_managers.element_at(0);
			hm.check_hull_synapses();
			hm.check_for_reset();
		}
	}
}
