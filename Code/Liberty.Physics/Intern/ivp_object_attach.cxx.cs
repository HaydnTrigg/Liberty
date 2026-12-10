
namespace Liberty.Physics;

public partial class IVP_Object_Attach
{
	public static void attach_object(IVP_Real_Object parent, IVP_Real_Object attached_object,
		IVP_DOUBLE max_distance_attached_object_to_parent)
	{
		if (max_distance_attached_object_to_parent < 0.0f)
		{
			IVP_Time time = parent.get_environment().get_current_time();
			IVP_U_Point parents_mass_center = default;
			parent.get_core().inline_calc_at_position(time, ref parents_mass_center);

			IVP_U_Point attached_mass_center = default;
			attached_object.get_core().inline_calc_at_position(time, ref attached_mass_center);

			max_distance_attached_object_to_parent = IVP_Inline_Math.sqrtd(parents_mass_center.quad_distance_to(in attached_mass_center));
		}

		if (IVP_MTIS_SIMULATED(parent.get_movement_state()))
		{
			if (!IVP_MTIS_SIMULATED(attached_object.get_movement_state()))
			{
				attached_object.revive_object_for_simulation();
			}
		}
		else
		{
			if (IVP_MTIS_SIMULATED(attached_object.get_movement_state()))
			{
				parent.revive_object_for_simulation();
			}
		}

		IVP_Core old_core = attached_object.get_core();

		IVP_Cache_Object co = attached_object.get_cache_object_no_lock();
		IVP_U_Quat q_world_f_object = co.q_world_f_object;
		IVP_U_Point shift_world_f_object = default; shift_world_f_object.set(in co.m_world_f_object.get_position());

		IVP_Core ncore = parent.get_core();

		IVP_DOUBLE radius = max_distance_attached_object_to_parent + old_core.upper_limit_radius;
		if (radius > ncore.upper_limit_radius)
		{
			ncore.upper_limit_radius = radius;
		}

		IVP_DOUBLE max_surface_deviation = max_distance_attached_object_to_parent + old_core.max_surface_deviation;
		if (max_surface_deviation > ncore.max_surface_deviation)
		{
			ncore.max_surface_deviation = max_surface_deviation;
		}

		{
			attached_object.unlink_contact_points(IVP_TRUE);
			old_core.unlink_obj_from_core_and_maybe_destroy(attached_object);
			attached_object.physical_core = ncore;
			attached_object.friction_core = ncore;
			attached_object.original_core = ncore;
			ncore.core_add_link_to_obj(attached_object);
		}
		{
			attached_object.flags.object_movement_state = parent.get_movement_state();
		}

		reposition_object_Ros(null, attached_object, in q_world_f_object, in shift_world_f_object, IVP_FALSE);

		ncore.values_changed_recalc_redundants();
	}

	public static void detach_object(IVP_Real_Object attached_object, IVP_Template_Real_Object t)
	{
		attached_object.unlink_contact_points(IVP_TRUE);

		IVP_Environment env = attached_object.get_environment();
		IVP_Core old_core = attached_object.get_core();

		IVP_U_Quat q_world_f_object = default;
		IVP_U_Point position_ws = default;

		{
			IVP_Cache_Object co = attached_object.get_cache_object_no_lock();
			q_world_f_object = co.q_world_f_object;
			position_ws.set(in co.m_world_f_object.get_position());
		}

		IVP_U_Float_Point speed_ws = default;
		old_core.get_surface_speed_ws(in position_ws, ref speed_ws);

		IVP_U_Float_Point rot_speed_cs = default;
		rot_speed_cs.set(in old_core.rot_speed);

		IVP_DOUBLE moved_distance_val = attached_object.get_shift_core_f_object().real_length();

		if (t.get_nocoll_group_ident()[0] != 0)
		{
			System.ReadOnlySpan<byte> src = t.get_nocoll_group_ident();
			int n;
			for (n = 0; n < IVP_NO_COLL_GROUP_STRING_LEN && src[n] != 0; n++) attached_object.nocoll_group_ident[n] = src[n];
			for (; n < IVP_NO_COLL_GROUP_STRING_LEN; n++) attached_object.nocoll_group_ident[n] = 0;
		}
		IVP_BOOL old_core_simulated = IVP_MTIS_SIMULATED(old_core.movement_state) ? IVP_TRUE : IVP_FALSE;
		{
			int n_objs = old_core.objects.len();
			old_core.unlink_obj_from_core_and_maybe_destroy(attached_object);
			if (n_objs <= 1) old_core = null;
			if (old_core != null)
			{
				old_core.values_changed_recalc_redundants();
			}
		}
		{
			attached_object.flags.object_movement_state = IVP_MT_NOT_SIM;
			attached_object.physical_core = new IVP_Core(attached_object, in q_world_f_object, in position_ws, IVP_FALSE , t.enable_piling_optimization);

			attached_object.friction_core = attached_object.physical_core;
			attached_object.original_core = attached_object.physical_core;

			if (t.material != null)
			{
				attached_object.l_default_material = t.material;
			}

			if (t.client_data != null)
			{
				attached_object.client_data = t.client_data;
			}

			attached_object.extra_radius = t.extra_radius;
			attached_object.init_object_core(env, t);
		}

		if (old_core_simulated != IVP_FALSE)
		{
			attached_object.get_core().fire_event_object_frozen();
			attached_object.ensure_in_simulation_now();

			attached_object.get_core().speed.set(in speed_ws);
			attached_object.get_core().rot_speed.set(in rot_speed_cs);

			IVP_DOUBLE delta_time_till_next_PSI = env.get_next_PSI_time() - env.get_current_time();
			IVP_Vector_of_Hulls_128 active_hull_managers = new IVP_Vector_of_Hulls_128();
			IVP_Core my_core = attached_object.get_core();
			if (my_core.physical_unmoveable == IVP_FALSE)
			{
				IVP_Hull_Manager h_manager = attached_object.get_hull_manager();
				h_manager.jump_add_hull(moved_distance_val, 0.0f);

				IVP_Event_Sim es = new IVP_Event_Sim(env, delta_time_till_next_PSI);
				IVP_Calc_Next_PSI_Solver nps = new IVP_Calc_Next_PSI_Solver(my_core);
				nps.calc_next_PSI_matrix(es, active_hull_managers);
				my_core.tmp_null.old_sync_info = null;
				IVP_Calc_Next_PSI_Solver.commit_all_hull_managers(env, active_hull_managers);
				attached_object.recalc_exact_mindists_of_object();
				attached_object.update_exact_mindist_events_of_object();
			}
		}
	}

	public static IVP_RETURN_TYPE reposition_object_Ros(IVP_Real_Object parent, IVP_Real_Object attached_object,
		in IVP_U_Quat q_Ros_f_Aos,
		in IVP_U_Point shift_Ros_f_Aos,
		IVP_BOOL check_before_moving)
	{
		IVP_U_Matrix m_world_f_Ros = default;
		if (parent != null)
		{
			IVP_Cache_Object co = parent.get_cache_object_no_lock();
			m_world_f_Ros = co.m_world_f_object;
		}
		else
		{
			m_world_f_Ros.init();
		}

		IVP_U_Matrix m_Ros_F_Aos = default;
		q_Ros_f_Aos.set_matrix(ref m_Ros_F_Aos);
		m_Ros_F_Aos.vv.set(in shift_Ros_f_Aos);

		IVP_U_Matrix m_ws_f_Aos = default;
		m_world_f_Ros.mmult4(in m_Ros_F_Aos, ref m_ws_f_Aos);

		IVP_U_Matrix m_world_f_core = default;
		{
			IVP_Time current_time = attached_object.get_environment().get_current_time();
			IVP_U_Quat q_world_f_core = default;
			attached_object.get_core().inline_calc_at_quaternion(current_time, ref q_world_f_core);
			q_world_f_core.set_matrix(ref m_world_f_core);
			attached_object.get_core().inline_calc_at_position(current_time, ref m_world_f_core.vv);
		}

		IVP_U_Matrix m_Aos_f_Rcs = default; m_ws_f_Aos.mimult4(in m_world_f_core, ref m_Aos_f_Rcs);

		attached_object.set_new_m_object_f_core(in m_Aos_f_Rcs);

		IVP_DOUBLE diff = 0.01f;
		IVP_DOUBLE moved_distance_val = 0.0f;

		IVP_Hull_Manager h_manager = attached_object.get_hull_manager();
		h_manager.jump_add_hull(diff, moved_distance_val);

		IVP_Cache_Object_Manager.invalid_cache_object(attached_object);
		attached_object.recalc_exact_mindists_of_object();
		attached_object.recalc_invalid_mindists_of_object();

		h_manager.check_hull_synapses();
		h_manager.check_for_reset();

		return IVP_OK;
	}
}
