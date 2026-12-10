
using System.Runtime.InteropServices;

namespace Liberty.Physics;

internal static class ivp_core_cxx
{
	internal const float IVP_SAFETY_FACTOR_HULL = 1.1f;

	internal const float IVP_MINIMAL_TRANS_SPEED_PER_PSI_SHORT = 0.01f;
	internal const float IVP_MINIMAL_ROT_SPEED_PER_PSI_SHORT = 0.005f;
	internal const float IVP_MINIMAL_TRANS_SPEED_PER_PSI_LONG = 0.1f;
	internal const float IVP_MINIMAL_ROT_SPEED_PER_PSI_LONG = 0.2f;

	internal const float IVP_HAS_MOVED_LONG_TIME = 4.0f;

	internal const float MAX_PLAUSIBLE_LEN = 100000.0f;
}

public unsafe partial class IVP_Core
{
	public void get_surface_speed_on_test(in IVP_U_Float_Point point_cs,
		in IVP_U_Float_Point center_speed_ws,
		in IVP_U_Float_Point rot_speed_cs,
		ref IVP_U_Float_Point speed_out_ws)
	{
		IVP_U_Float_Point speed_cs = default;
		speed_cs.inline_calc_cross_product(in rot_speed_cs, in point_cs);
		this.m_world_f_core_last_psi.inline_vmult3(in speed_cs, ref speed_out_ws);
		speed_out_ws.add(in center_speed_ws);
	}

	public void get_surface_speed_ws(in IVP_U_Point position_ws_in, ref IVP_U_Float_Point speed_ws_out)
	{
		IVP_U_Float_Point av_ws = default;
		get_m_world_f_core_PSI().vmult3(in this.rot_speed, ref av_ws);
		IVP_U_Float_Point pos_rel = default; pos_rel.subtract(in position_ws_in, in get_position_PSI());
		IVP_U_Float_Point cross = default; cross.inline_calc_cross_product(in av_ws, in pos_rel);
		speed_ws_out.add(in speed, in cross);
	}

	public static void get_diff_surface_speed_of_two_cores_on_test(IVP_Core this_core, IVP_Core other_core,
		in IVP_U_Float_Point obj_point_this, in IVP_U_Float_Point obj_point_other,
		in IVP_U_Float_Point trans_speed0, in IVP_U_Float_Point rot_speed0,
		in IVP_U_Float_Point trans_speed1, in IVP_U_Float_Point rot_speed1,
		ref IVP_U_Float_Point diff_speed_this_minus_other_out)
	{
		IVP_U_Float_Point world_this = default, world_other = default;
		if (this_core.physical_unmoveable == IVP_FALSE)
		{
			this_core.get_surface_speed_on_test(in obj_point_this, in trans_speed0, in rot_speed0, ref world_this);
		}
		else
		{
			world_this.set_to_zero();
		}

		if (other_core.physical_unmoveable == IVP_FALSE)
		{
			other_core.get_surface_speed_on_test(in obj_point_other, in trans_speed1, in rot_speed1, ref world_other);
		}
		else
		{
			world_other.set_to_zero();
		}
		diff_speed_this_minus_other_out.subtract(in world_this, in world_other);
	}

	public IVP_DOUBLE calc_virt_mass_worst_case(in IVP_U_Float_Point core_point)
	{
		IVP_U_Float_Point worst_direction = default;
		worst_direction.k[0] = core_point.k[1] * core_point.k[1] + core_point.k[2] * core_point.k[2];
		worst_direction.k[1] = core_point.k[0] * core_point.k[0] + core_point.k[2] * core_point.k[2];
		worst_direction.k[2] = core_point.k[0] * core_point.k[0] + core_point.k[1] * core_point.k[1];
		worst_direction.set_pairwise_mult(in worst_direction, in this.get_inv_rot_inertia());
		IVP_DOUBLE max_of_coords = worst_direction.k[0];
		if (worst_direction.k[1] > max_of_coords)
		{
			max_of_coords = worst_direction.k[1];
		}
		if (worst_direction.k[2] > max_of_coords)
		{
			max_of_coords = worst_direction.k[2];
		}
		IVP_DOUBLE dv;

		if (pinned == IVP_FALSE)
		{
			dv = this.get_inv_mass() + max_of_coords;
		}
		else
		{
			dv = 1.0f + max_of_coords;
		}

		IVP_DOUBLE ret = 1.0f / dv;
		return ret;
	}

	public void revive_adjacent_to_unmoveable()
	{
		this.environment.get_sim_unit_mem().start_memory_transaction();

		int d;
		for (d = this.objects.len() - 1; d >= 0; d--)
		{
			IVP_Real_Object r_obj = this.objects.element_at(d);
			IVP_Synapse_Friction fr_synapse, next_syn;
			IVP_Contact_Point fr_mindist;
			IVP_Friction_System fs;
			fr_synapse = r_obj.get_first_friction_synapse();
			while (fr_synapse != null)
			{
				next_syn = fr_synapse.get_next();

				fr_mindist = fr_synapse.get_contact_point();
				fs = fr_mindist.l_friction_system;
				fs.union_find_necessary = IVP_TRUE;
				IVP_Core other_core;
				other_core = fr_mindist.get_synapse(0).l_obj.get_core();
				if (other_core == this)
				{
					other_core = fr_mindist.get_synapse(1).l_obj.get_core();
				}
				if (other_core.physical_unmoveable != IVP_FALSE)
				{
					fr_mindist.Delete(); fr_mindist = null;
				}
				else
				{
					other_core.ensure_all_core_objs_in_simulation();
					fr_mindist.recalc_friction_s_vals();
					IVP_Impact_Solver_Long_Term info = new IVP_Impact_Solver_Long_Term();
					fr_mindist.read_materials_for_contact_situation(info);
					fr_mindist.calc_virtual_mass_of_mindist();
				}
				fr_synapse = next_syn;
			}
		}

		this.environment.get_sim_unit_mem().end_memory_transaction();
	}

	public void values_changed_recalc_redundants()
	{
		int d;

		environment.sim_unit_mem.start_memory_transaction();

		calc_calc();

		environment.sim_unit_mem.end_memory_transaction();

		IVP_Movement_Type mt_for_objs;
		if (this.physical_unmoveable != IVP_FALSE)
		{
			mt_for_objs = IVP_MT_STATIC;
			this.movement_state = IVP_MT_NOT_SIM;
		}
		else
		{
			if (this.movement_state > IVP_MT_NOT_SIM)
			{
				this.movement_state = IVP_MT_NOT_SIM;
			}
			mt_for_objs = (IVP_Movement_Type)movement_state;
		}

		for (d = this.objects.len() - 1; d >= 0; d--)
		{
			IVP_Real_Object r_obj = this.objects.element_at(d);
			r_obj.set_movement_state(mt_for_objs);
		}

		if (this.physical_unmoveable == IVP_FALSE)
		{

			this.ensure_core_to_be_in_simulation();

			environment.sim_unit_mem.start_memory_transaction();

			for (d = this.objects.len() - 1; d >= 0; d--)
			{
				IVP_Real_Object r_obj = this.objects.element_at(d);

				IVP_Contact_Point fr_mindist;
				IVP_Synapse_Friction fr_synapse;
				IVP_Friction_System fs = null;
				fr_synapse = r_obj.get_first_friction_synapse();
				if (fr_synapse != null)
				{
					fr_mindist = fr_synapse.get_contact_point();
					fs = fr_mindist.l_friction_system;
				}

				for (; fr_synapse != null; fr_synapse = fr_synapse.get_next())
				{
					fr_mindist = fr_synapse.get_contact_point();
					IVP_Friction_System next_fs = fr_mindist.l_friction_system;
					if (next_fs != fs)
					{
						fs.fusion_friction_systems(next_fs);
					}
					IVP_Impact_Solver_Long_Term info = new IVP_Impact_Solver_Long_Term();
					fr_mindist.recalc_friction_s_vals();
					fr_mindist.read_materials_for_contact_situation(info);
					fr_mindist.calc_virtual_mass_of_mindist();
				}
			}
			environment.sim_unit_mem.end_memory_transaction();
		}
		else
		{

			this.stop_movement_without_collision_recheck();

			revive_adjacent_to_unmoveable();

			for (d = this.objects.len() - 1; d >= 0; d--)
			{
				IVP_Real_Object r_obj = this.objects.element_at(d);
				IVP_Synapse_Friction fr_synapse, next_syn;
				IVP_Contact_Point fr_mindist;
				fr_synapse = r_obj.get_first_friction_synapse();
				while (fr_synapse != null)
				{
					next_syn = fr_synapse.get_next();
					fr_mindist = fr_synapse.get_contact_point();
					IVP_Core other_core;
					other_core = fr_mindist.get_synapse(0).l_obj.get_core();
					if (other_core == this)
					{
						other_core = fr_mindist.get_synapse(1).l_obj.get_core();
					}

					fr_synapse = next_syn;
				}
			}
		}
	}

	public IVP_DOUBLE calc_correct_virt_mass(in IVP_U_Float_Point core_point, in IVP_U_Float_Point direction_core, in IVP_U_Float_Point direction_world)
	{
		if (pinned == IVP_FALSE)
		{
			IVP_U_Float_Point ret_center_speed = default, ret_rot_speed = default;
			this.test_push_core(in core_point, in direction_core, in direction_world, ref ret_center_speed, ref ret_rot_speed);

			IVP_U_Float_Point ret_world_speed = default;
			this.get_surface_speed_on_test(in core_point, in ret_center_speed, in ret_rot_speed, ref ret_world_speed);
			IVP_DOUBLE speed_after_test_push = ret_world_speed.real_length();
			return 1.0f / speed_after_test_push;
		}
		else
		{
			return 1.0f;
		}
	}

	public IVP_DOUBLE get_energy_on_test(in IVP_U_Float_Point speed_vec, in IVP_U_Float_Point rot_speed_vec)
	{
		IVP_DOUBLE energy = speed_vec.quad_length() * this.get_mass();
		IVP_U_Float_Point hp = default;
		hp.set_pairwise_mult(in rot_speed_vec, in rot_speed_vec);
		energy += hp.dot_product(in get_rot_inertia());
		return 0.5f * energy;
	}

	public void set_radius(IVP_FLOAT upper_limit, IVP_FLOAT max_dev)
	{
		upper_limit_radius = upper_limit;
		max_surface_deviation = max_dev;
	}

	public void calc_at_matrix(IVP_Time current_time, ref IVP_U_Matrix m_world_f_core_out)
	{
		while (IVP_MTIS_SIMULATED(movement_state))
		{
			IVP_DOUBLE d_time = current_time - time_of_last_psi;
			if (d_time == 0.0f) break;
			{
				IVP_U_Quat res = default;
				res.set_interpolate_smoothly(in q_world_f_core_last_psi, in q_world_f_core_next_psi, d_time * i_delta_time);
				res.set_matrix(ref m_world_f_core_out);
				m_world_f_core_out.vv.add_multiple(in pos_world_f_core_last_psi, in delta_world_f_core_psis, d_time);
			}
			return;
		}
		m_world_f_core_out = m_world_f_core_last_psi;
	}

	public void abort_all_async_pushes()
	{
		this.rot_speed_change.set_to_zero();
		this.speed_change.set_to_zero();
	}

	public void global_damp_core(IVP_DOUBLE d_time)
	{
		IVP_Core my_core = this;

		if (my_core.movement_state >= IVP_MT_SLOW)
		{
			IVP_FLOAT s_add_on = 0.1f;
			IVP_U_Float_Point add_on = new IVP_U_Float_Point(s_add_on, s_add_on, s_add_on);
			IVP_U_Float_Point rot_damp_factor = default;
			rot_damp_factor.add(in my_core.rot_speed_damp_factor, in add_on);

			my_core.damp_object(d_time,
				in rot_damp_factor,
				my_core.speed_damp_factor + s_add_on);
		}
		else
		{
			my_core.damp_object(d_time,
				in my_core.rot_speed_damp_factor,
				my_core.speed_damp_factor);
		}
	}

	public void async_center_push_core_multiple_ws(in IVP_U_Float_Point delta_speed, IVP_DOUBLE factor)
	{
		this.speed_change.add_multiple(in delta_speed, factor * get_inv_mass());
	}

	public void damp_object(IVP_DOUBLE delta_time_, in IVP_U_Float_Point rotation_factor, IVP_DOUBLE speed_factor)
	{
		IVP_U_Float_Point rot = default;
		rot.set_multiple(in rotation_factor, delta_time_);

		IVP_DOUBLE qlen = rot.quad_length();

		IVP_U_Float_Point r_factor = default;
		if (qlen < 0.5f)
		{
			r_factor.set(1.0f - rot.k[0], 1.0f - rot.k[1], 1.0f - rot.k[2]);
		}
		else
		{
			r_factor.set(IVP_Inline_Math.ivp_expf(-rot.k[0]),
				IVP_Inline_Math.ivp_expf(-rot.k[1]),
				IVP_Inline_Math.ivp_expf(-rot.k[2]));
		}

		IVP_DOUBLE sf = speed_factor * delta_time_;
		if (sf < 0.9f)
		{
			speed_factor = 1.0f - sf;
		}
		else
		{
			speed_factor = IVP_Inline_Math.ivp_expf(-sf);
		}
		IVP_Core pc = this;
		pc.rot_speed.set_pairwise_mult(in pc.rot_speed, in r_factor);
		pc.speed.mult(speed_factor);
	}

	public void set_rotation_inertia(in IVP_U_Float_Point r)
	{
		rot_inertia.set(in r);
		this.calc_calc();
	}

	public void get_surface_speed(in IVP_U_Float_Point point_core, ref IVP_U_Float_Point speed_world_out)
	{
		this.get_surface_speed_on_test(in point_core, in this.speed, in this.rot_speed, ref speed_world_out);
	}

	public void async_push_core(in IVP_U_Float_Point point_cs,
		in IVP_U_Float_Point impulse_in_core,
		in IVP_U_Float_Point impulse_in_world)
	{
		IVP_U_Float_Point rot_change = default, center_change = default;
		this.test_push_core(in point_cs, in impulse_in_core, in impulse_in_world, ref center_change, ref rot_change);

		rot_speed_change.add(in rot_change);
		speed_change.add(in center_change);
	}

	public void async_rot_push_core_multiple_ws(in IVP_U_Float_Point angular_impulse_ws, IVP_DOUBLE factor)
	{
		ref readonly IVP_U_Matrix m_world_f_core = ref get_m_world_f_core_PSI();
		IVP_U_Float_Point angular_impulse_cs = default;
		m_world_f_core.vimult3(in angular_impulse_ws, ref angular_impulse_cs);

		IVP_U_Float_Point h = default;
		h.set_pairwise_mult(in angular_impulse_cs, in get_inv_rot_inertia());
		rot_speed_change.add_multiple(in h, factor);
	}

	public void test_push_core(in IVP_U_Float_Point point_cs,
		in IVP_U_Float_Point impulse_in_core, in IVP_U_Float_Point impulse_in_world,
		ref IVP_U_Float_Point speed_out, ref IVP_U_Float_Point rot_out)
	{
		IVP_U_Float_Point distances_2d = default;
		distances_2d.inline_calc_cross_product(in point_cs, in impulse_in_core);
		rot_out.set_pairwise_mult(in distances_2d, in this.get_inv_rot_inertia());
		speed_out.set_multiple(in impulse_in_world, this.get_inv_mass());
	}

	public void async_rot_push_core_multiple_cs(in IVP_U_Float_Point normized_core_axis, IVP_DOUBLE rot_impulse)
	{
		IVP_U_Float_Point h = default;
		h.set_pairwise_mult(in normized_core_axis, in get_inv_rot_inertia());
		rot_speed_change.add_multiple(in h, rot_impulse);
	}

	public void commit_all_async_pushes()
	{
		this.rot_speed.add(in this.rot_speed_change);
		this.speed.add(in this.speed_change);
		this.speed_change.set_to_zero();
		this.rot_speed_change.set_to_zero();
	}

	public void calc_next_PSI_matrix_zero_speed(IVP_Event_Sim es)
	{
		i_delta_time = es.i_delta_time;

		q_world_f_core_next_psi = q_world_f_core_last_psi;

		this.abs_omega = 0.0f;
		this.speed.set_to_zero();
		this.delta_world_f_core_psis.set_to_zero();
		this.current_speed = 0.0f;
		this.max_surface_rot_speed = 0.0f;
		this.rotation_axis_world_space.set(1.0f, 0.0f, 0.0f);

	}

	public void core_add_link_to_obj(IVP_Real_Object add_obj)
	{
		this.objects.add(add_obj);
	}

	public void unlink_obj_from_core_and_maybe_destroy(IVP_Real_Object remove_obj)
	{
		this.objects.remove(remove_obj);
		if (this.objects.len() == 0)
		{
			if (IVP_MTIS_SIMULATED(movement_state))
			{
				this.stop_physical_movement();
			}

			this.Delete();
		}
	}

	public void stop_movement_without_collision_recheck()
	{
		this.movement_state = IVP_MT_NOT_SIM;
		this.speed.set_to_zero();
		this.rot_speed.set_to_zero();
		this.speed_change.set_to_zero();
		this.rot_speed_change.set_to_zero();
		this.delta_world_f_core_psis.set_to_zero();

		IVP_Event_Sim es = new IVP_Event_Sim(environment);
		calc_next_PSI_matrix_zero_speed(es);
	}

	public void stop_physical_movement()
	{
		stop_movement_without_collision_recheck();
		IVP_Time time = environment.get_current_time();
		for (int c = objects.len() - 1; c >= 0; c--)
		{
			IVP_Real_Object r_obj = this.objects.element_at(c);
			r_obj.set_movement_state(IVP_MT_NOT_SIM);
			environment.get_mindist_manager().recheck_ov_element(r_obj);
			IVP_Hull_Manager h_manager = r_obj.get_hull_manager();
			h_manager.exit_hull_for_simulation(time);
			if (r_obj.cache_object != null)
			{
				IVP_Cache_Object_Manager.invalid_cache_object(r_obj);
			}
		}
	}

	public void reset_freeze_check_values()
	{
		IVP_Time time = environment.get_current_time();
		this.time_of_calm_reference[0] = time.get_time();
		this.time_of_calm_reference[1] = time.get_time();
	}

	public void init_core_for_simulation()
	{
		movement_state = IVP_MT_MOVING;

		IVP_Time time = environment.get_current_time();

		IVP_Time last_time = time - environment.get_delta_PSI_time();
		this.time_of_last_psi = last_time;

		reset_freeze_check_values();

		this.time_of_last_psi = time;
		for (int c = objects.len() - 1; c >= 0; c--)
		{
			IVP_Real_Object r_obj = this.objects.element_at(c);
			r_obj.set_movement_state(IVP_MT_MOVING);
			IVP_Hull_Manager h_manager = r_obj.get_hull_manager();
			h_manager.init_hull_for_simulation();
			r_obj.get_all_near_mindists();
		}
	}

	public void synchronize_with_rot_z()
	{
		tmp_null.old_sync_info = new IVP_Old_Sync_Rot_Z();
		tmp_null.old_sync_info.was_pushed_during_i_s = IVP_FALSE;

		IVP_Time current_time = environment.get_current_time();

		tmp_null.old_sync_info.old_sync_rot_speed.set(in rot_speed);
		tmp_null.old_sync_info.old_sync_q_world_f_core_next_psi = q_world_f_core_next_psi;

		IVP_U_Quat q_core_f_core = default; q_core_f_core.set_invert_mult(in q_world_f_core_last_psi, in q_world_f_core_next_psi);
		inline_calc_at_quaternion(current_time, ref q_world_f_core_next_psi);
		q_world_f_core_next_psi.set_matrix(ref m_world_f_core_last_psi);
		inline_calc_at_position(current_time, ref m_world_f_core_last_psi.vv);

		if (this.rot_inertias_are_equal == IVP_FALSE)
		{
			IVP_DOUBLE f = 2.0f * i_delta_time;
			rot_speed.set(f * IVP_Inline_Math.asind(q_core_f_core.x),
				f * IVP_Inline_Math.asind(q_core_f_core.y),
				f * IVP_Inline_Math.asind(q_core_f_core.z));
		}
	}

	public void undo_synchronize_rot_z()
	{
		rot_speed.set(in tmp_null.old_sync_info.old_sync_rot_speed);
		q_world_f_core_next_psi = tmp_null.old_sync_info.old_sync_q_world_f_core_next_psi;
		tmp_null.old_sync_info = null;
	}

	public void calc_calc()
	{
		ref IVP_U_Float_Hesse iri = ref inv_rot_inertia;

		ref readonly IVP_U_Float_Point ri = ref get_rot_inertia();

		iri.set(1.0f / ri.k[0], 1.0f / ri.k[1], 1.0f / ri.k[2]);
		iri.hesse_val = 1.0f / get_mass();

		IVP_U_Float_Point diff_vec = new IVP_U_Float_Point(iri.k[1] - iri.k[2],
			iri.k[2] - iri.k[0],
			iri.k[0] - iri.k[1]);

		IVP_DOUBLE qdiff = diff_vec.quad_length();
		IVP_DOUBLE qrlen = iri.quad_length();
		const IVP_DOUBLE eps = 0.1f;
		if (qdiff < qrlen * (eps * eps))
		{
			rot_inertias_are_equal = IVP_TRUE;
		}
		else
		{
			rot_inertias_are_equal = IVP_FALSE;
		}

		inv_object_diameter = 0.5f / upper_limit_radius;
	}

	public void transform_PSI_matrizes_core(in IVP_U_Matrix m_core_f_core)
	{
		m_world_f_core_last_psi.mmult4(in m_core_f_core, ref m_world_f_core_last_psi);
		pos_world_f_core_last_psi.set(in m_world_f_core_last_psi.get_position());
		q_world_f_core_last_psi.set_quaternion(in m_world_f_core_last_psi);
		q_world_f_core_next_psi = q_world_f_core_last_psi;
	}

	protected void init(IVP_Real_Object io)
	{
		fast_piling_allowed_flag = 0;
		physical_unmoveable = 0;
		is_in_wakeup_vec = 0;
		rot_inertias_are_equal = 0;
		pinned = 0;
		upper_limit_radius = 0.0f;
		max_surface_deviation = 0.0f;
		environment = null;
		car_wheel = null;
		rot_inertia = default;
		rot_speed_damp_factor = default;
		inv_rot_inertia = default;
		speed_damp_factor = 0.0f;
		inv_object_diameter = 0.0f;
		spin_clipping = null;
		objects = new IVP_Vector_of_Objects();
		core_friction_info = default;
		movement_state = 0;
		temporarily_unmovable = 0;
		impacts_since_last_PSI = 0;
		time_of_last_psi = default;
		i_delta_time = 0.0f;
		rot_speed_change = default;
		speed_change = default;
		rot_speed = default;
		speed = default;
		pos_world_f_core_last_psi = default;
		delta_world_f_core_psis = default;
		q_world_f_core_last_psi = default;
		q_world_f_core_next_psi = default;
		m_world_f_core_last_psi = default;
		rotation_axis_world_space = default;
		current_speed = 0.0f;
		abs_omega = 0.0f;
		max_surface_rot_speed = 0.0f;
		ivp_serial = 0;
		controllers_of_core = new IVP_U_Vector<IVP_Controller>();
		merged_core_which_replace_this_core = null;
		sim_unit_of_core = null;
		time_of_calm_reference = default;
		q_world_f_core_calm_reference = default;
		position_world_f_core_calm_reference = default;
		tmp = default;
		tmp_null = default;
		mindist_event_already_done = 0;

		objects.reset();
		objects.add(io);
		environment = io.get_environment();
		ivp_serial = environment.get_next_serial();

		sim_unit_of_core = new IVP_Simulation_Unit();
		sim_unit_of_core.add_sim_unit_core(this);
		sim_unit_of_core.set_unit_movement_type(IVP_MT_NOT_SIM);
		this.add_core_controller(environment.standard_gravity_controller);
		movement_state = IVP_MT_NOT_SIM;
	}

	public IVP_Core(IVP_Real_Object io, in IVP_U_Quat q_world_f_object_init, in IVP_U_Point position, IVP_BOOL physical_unmoveable_, IVP_BOOL enable_piling_optimization)
	{
		init(io);
		physical_unmoveable = physical_unmoveable_;

		environment.get_sim_units_manager().add_sim_unit_to_manager(sim_unit_of_core);

		q_world_f_core_last_psi = q_world_f_object_init;
		q_world_f_core_last_psi.normize_quat();
		q_world_f_core_next_psi = q_world_f_core_last_psi;
		pos_world_f_core_last_psi.set(in position);
		delta_world_f_core_psis.set_to_zero();

		q_world_f_core_last_psi.set_matrix(ref m_world_f_core_last_psi);
		m_world_f_core_last_psi.vv.set(in position);

		set_radius(1000.0f, 1000.0f);
		this.set_fast_piling_allowed(enable_piling_optimization);
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		this.environment.remove_revive_core(this);

		if (this.physical_unmoveable == IVP_TRUE)
		{
			if (this.core_friction_info.for_unmoveables.l_friction_info_hash != null)
			{
				this.core_friction_info.for_unmoveables.l_friction_info_hash.Delete();
				this.core_friction_info.for_unmoveables.l_friction_info_hash = null;
			}
		}
		else
		{
			int i;
			IVP_Controller my_controller;
			for (i = controllers_of_core.len() - 1; i >= 0; i--)
			{
				my_controller = controllers_of_core.element_at(i);
				my_controller.core_is_going_to_be_deleted_event(this);
			}
		}
		if (this.sim_unit_of_core != null)
		{
			this.sim_unit_of_core.sim_unit_remove_core(this);
		}
		NativeMemory.Free(spin_clipping); spin_clipping = null;
	}

	public IVP_Movement_Type calc_movement_state(IVP_Time psi_time)
	{
		while (true)
		{
			IVP_DOUBLE qdist = pos_world_f_core_last_psi.quad_distance_to(in position_world_f_core_calm_reference[0]);
			if (qdist > ivp_core_cxx.IVP_MINIMAL_TRANS_SPEED_PER_PSI_SHORT * ivp_core_cxx.IVP_MINIMAL_TRANS_SPEED_PER_PSI_SHORT) break;

			IVP_DOUBLE qrot_sum = q_world_f_core_next_psi.inline_estimate_q_diff_to(in q_world_f_core_calm_reference[0]);
			if (qrot_sum * upper_limit_radius * upper_limit_radius > ivp_core_cxx.IVP_MINIMAL_ROT_SPEED_PER_PSI_SHORT * ivp_core_cxx.IVP_MINIMAL_ROT_SPEED_PER_PSI_SHORT) break;

			if (psi_time - time_of_calm_reference[0] > environment.get_freeze_manager().freeze_check_dtime)
			{
				return IVP_MT_CALM;
			}
			return IVP_MT_SLOW;
		}
		q_world_f_core_calm_reference[0].set(in q_world_f_core_next_psi);
		position_world_f_core_calm_reference[0].set(in pos_world_f_core_last_psi);
		this.time_of_calm_reference[0] = psi_time.get_time();

		while (true)
		{
			IVP_DOUBLE q_dist = pos_world_f_core_last_psi.quad_distance_to(in position_world_f_core_calm_reference[1]);
			if (q_dist > ivp_core_cxx.IVP_MINIMAL_TRANS_SPEED_PER_PSI_LONG * ivp_core_cxx.IVP_MINIMAL_TRANS_SPEED_PER_PSI_LONG) break;

			IVP_DOUBLE qrot_sum = q_world_f_core_last_psi.inline_estimate_q_diff_to(in q_world_f_core_calm_reference[1]);
			if (qrot_sum * upper_limit_radius * upper_limit_radius > ivp_core_cxx.IVP_MINIMAL_ROT_SPEED_PER_PSI_LONG * ivp_core_cxx.IVP_MINIMAL_ROT_SPEED_PER_PSI_LONG) break;

			if (psi_time - time_of_calm_reference[1] > ivp_core_cxx.IVP_HAS_MOVED_LONG_TIME)
			{
				return IVP_MT_CALM;
			}
			return IVP_MT_MOVING;
		}

		q_world_f_core_calm_reference[1].set(in q_world_f_core_last_psi);
		position_world_f_core_calm_reference[1].set(in pos_world_f_core_last_psi);
		this.time_of_calm_reference[1] = psi_time.get_time();

		return IVP_MT_MOVING;
	}

	public void update_exact_mindist_events_of_core()
	{
		this.mindist_event_already_done = environment.mindist_event_timestamp_reference;
		for (int c = objects.len() - 1; c >= 0; c--)
		{
			IVP_Real_Object obj = this.objects.element_at(c);
			obj.update_exact_mindist_events_of_object();
		}
	}

	public void set_mass(IVP_FLOAT new_mass)
	{
		IVP_DOUBLE factor = new_mass / this.get_mass();
		ref IVP_U_Float_Hesse ri = ref rot_inertia;
		ri.mult(factor);
		ri.hesse_val = new_mass;
		this.calc_calc();
	}

	public IVP_Friction_Info_For_Core get_friction_info(IVP_Friction_System my_fr_system)
	{
		if (this.physical_unmoveable == IVP_TRUE)
		{
			IVP_Friction_Hash my_hash = this.core_friction_info.for_unmoveables.l_friction_info_hash;
			if (my_hash != null)
			{
				IVP_Friction_Info_For_Core fr_info;
				fr_info = my_hash.find_friction_info(my_fr_system);
				return fr_info;
			}
			else
			{
				return null;
			}
		}
		else
		{
			IVP_Friction_Info_For_Core my_info = this.core_friction_info.for_moveables.moveable_core_friction_info;
			if (my_info != null)
			{
				if (my_info.l_friction_system == my_fr_system)
				{
					return my_info;
				}
			}
			return null;
		}
	}

	public IVP_Friction_Info_For_Core moveable_core_has_friction_info()
	{
		return this.core_friction_info.for_moveables.moveable_core_friction_info;
	}

	public void add_friction_info(IVP_Friction_Info_For_Core my_fr_info)
	{
		if (this.physical_unmoveable == IVP_TRUE)
		{
			if (this.core_friction_info.for_unmoveables.l_friction_info_hash == null)
			{
				this.core_friction_info.for_unmoveables.l_friction_info_hash = new IVP_Friction_Hash(2);
			}
			this.core_friction_info.for_unmoveables.l_friction_info_hash.add_friction_info(my_fr_info);
		}
		else
		{
			this.core_friction_info.for_moveables.moveable_core_friction_info = my_fr_info;
		}
	}

	public void unlink_friction_info(IVP_Friction_Info_For_Core my_fr_info)
	{
		IVP_Friction_Info_For_Core my_info;
		if (this.physical_unmoveable == IVP_TRUE)
		{
			my_info = this.core_friction_info.for_unmoveables.l_friction_info_hash.remove_friction_info(my_fr_info);
		}
		else
		{
			this.core_friction_info.for_moveables.moveable_core_friction_info = null;
		}
	}

	public void delete_friction_info(IVP_Friction_Info_For_Core my_fr_info)
	{
		unlink_friction_info(my_fr_info);
	}

	public void ensure_core_to_be_in_simulation()
	{
		if (this.physical_unmoveable != IVP_FALSE)
		{
			return;
		}

		if (this.movement_state == IVP_MT_NOT_SIM)
		{
			IVP_Environment env = this.environment;
			this.sim_unit_of_core.sim_unit_revive_for_simulation(env);
		}
		else
		{
			this.sim_unit_of_core.sim_unit_ensure_cores_movement();
		}
	}

	public void ensure_all_core_objs_in_simulation()
	{
		for (int c = objects.len() - 1; c >= 0; c--)
		{
			IVP_Real_Object obj = this.objects.element_at(c);
			obj.ensure_in_simulation();
		}
	}
}
