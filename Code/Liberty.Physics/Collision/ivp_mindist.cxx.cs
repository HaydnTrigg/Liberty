
using System;

namespace Liberty.Physics;

internal static unsafe class ivp_mindist_cxx
{
	internal static IVP_Collision current_impact_mindist = null;
	internal static IVP_Collision delete_after_impact = null;

	internal static int update_exact_mindist_events_count = 0;

	internal static IVP_BOOL ivp_holds_impact_mindist(IVP_Collision c)
	{
		for (IVP_Collision held = current_impact_mindist; held != null; held = held.delegator as IVP_Collision)
		{
			if (held == c)
			{
				return IVP_TRUE;
			}
		}
		return IVP_FALSE;
	}

	internal sealed class IVP_MM_CMP_Key
	{
		public IVP_Array2<IVP_Real_Object> @object;
		public IVP_Array2<nint> ledge;
	}

	internal struct IVP_MM_CMP : IVP_Diff_Hash_CMP<IVP_Collision, IVP_MM_CMP_Key>
	{
		public static int calc_hash_index(IVP_MM_CMP_Key o)
		{
			int x = (int)o.ledge[0] ^ ((int)o.ledge[1] * 75);
			return x + 1023 * (x >> 8);
		}

		public static int calc_hash_index(IVP_Collision c, IVP_MM_CMP_Key ref_key)
		{
			IVP_Compact_Ledge** ledge = stackalloc IVP_Compact_Ledge*[2];
			c.get_ledges(ledge);
			int x = (int)(nint)ledge[0] ^ ((int)(nint)ledge[1] * 75);
			return x + 1023 * (x >> 8);
		}

		public static IVP_BOOL are_equal(IVP_Collision c, IVP_MM_CMP_Key search)
		{
			IVP_Compact_Ledge** ledge = stackalloc IVP_Compact_Ledge*[2];
			c.get_ledges(ledge);
			if ((nint)ledge[0] == search.ledge[0] && (nint)ledge[1] == search.ledge[1])
			{
				return IVP_TRUE;
			}

			return IVP_FALSE;
		}
	}

	internal sealed class IVP_Vector_of_Collisions_128 : IVP_U_Vector<IVP_Collision>
	{
		public IVP_Vector_of_Collisions_128() : base(128, true) { }
	}

	internal struct IVP_OO_CMP : IVP_Diff_Hash_CMP<IVP_Collision, IVP_Real_Object>
	{
		public static int calc_hash_index(IVP_Real_Object o)
		{
			int x = o.ivp_serial;
			return x + 1023 * (x >> 8);
		}

		public static int calc_hash_index(IVP_Collision c, IVP_Real_Object con)
		{
			IVP_Array2<IVP_Real_Object> objects = default;
			c.get_objects(objects);
			int x = objects[0].ivp_serial ^ objects[1].ivp_serial ^ con.ivp_serial;
			return x + 1023 * (x >> 8);
		}

		public static IVP_BOOL are_equal(IVP_Collision c, IVP_Real_Object search)
		{
			IVP_Array2<IVP_Real_Object> objects = default;
			c.get_objects(objects);
			if (objects[0] == search) return IVP_TRUE;
			if (objects[1] == search) return IVP_TRUE;
			return IVP_FALSE;
		}
	}

	internal sealed class IVP_Vector_of_OV_Elements_128 : IVP_U_Vector<IVP_OV_Element>
	{
		public IVP_Vector_of_OV_Elements_128() : base(128, true) { }
	}

}

public partial class IVP_Mindist_Settings
{
	public void set_collision_tolerance(IVP_DOUBLE t)
	{
		real_coll_dist = 0.1f * t;

		min_coll_dists = real_coll_dist + 0.9f * t;
		minimum_friction_dist = min_coll_dists + 0.0f * t;

		for (int i = IVP_MAX_STEPS_FOR_COLLDIST_DECREASE - 1; i >= 0; i--)
		{
			coll_dists[i] = min_coll_dists + (i / (IVP_DOUBLE)(IVP_MAX_STEPS_FOR_COLLDIST_DECREASE)) * (minimum_friction_dist - min_coll_dists);
		}
		friction_dist = minimum_friction_dist + 1.0f * t;

		keeper_dist = friction_dist + 0.3f * t;

		speed_after_keeper_dist = IVP_Inline_Math.ivp_sqrtf(2.0f * (keeper_dist - min_coll_dists) * 9.81f);
		distance_keepers_safety = 0.01f * t;
		max_distance_for_friction = friction_dist + 2.5f * t;
		max_distance_for_impact_system = friction_dist + 20.0f * t;

		min_vertical_speed_at_collision = 2.0f * t;

		mindist_change_force_dist = min_coll_dists * 0.1f;
	}

	public void set_event_queue_min_delta_time_base(IVP_DOUBLE @base)
	{
		event_queue_min_delta_time_base = @base;
	}

	public IVP_Mindist_Settings()
	{
		set_collision_tolerance(0.01f);
		set_event_queue_min_delta_time_base(1.0f);
		max_spawned_mindist_count = 1000;
	}
}

public unsafe partial class IVP_Mindist_Base
{
	public IVP_Mindist_Base(IVP_Collision_Delegator del) : base(del)
	{
		coll_type = IVP_COLL_NONE;
		synapse_sort_flag = 0;
		recalc_result = IVP_MDRR_OK;
		is_in_phantom_set = IVP_FALSE;
		mindist_status = IVP_MD_UNINITIALIZED;
		mindist_function = IVP_MF_COLLISION;
		coll_dist_selector = IVP_MAX_STEPS_FOR_COLLDIST_DECREASE - 1;
		disable_halfspace_optimization = IVP_FALSE;
		sum_angular_hull_time = 0.0f;
		index = IVP_U_MINLIST_UNUSED;
		ivp_serial = 0;
	}

	public override void get_objects(Span<IVP_Real_Object> objects_out)
	{
		objects_out[0] = get_mindist_synapse(0).get_object();
		objects_out[1] = get_mindist_synapse(1).get_object();
	}

	public override void get_ledges(IVP_Compact_Ledge** ledges_out)
	{
		ledges_out[0] = get_mindist_synapse(0).edge->get_compact_ledge();
		ledges_out[1] = get_mindist_synapse(1).edge->get_compact_ledge();
	}
}

public abstract partial class IVP_Collision
{
	protected virtual void Destruct()
	{
		if (this == ivp_mindist_cxx.current_impact_mindist)
		{
			ivp_mindist_cxx.current_impact_mindist = null;
		}
		if (this == ivp_mindist_cxx.delete_after_impact)
		{
			ivp_mindist_cxx.delete_after_impact = null;
		}
	}
}

public unsafe partial class IVP_Synapse
{
	public IVP_Compact_Ledge* get_ledge()
	{
		return edge->get_compact_ledge();
	}

	public override void hull_manager_is_reset(IVP_FLOAT dt, IVP_FLOAT center_dt)
	{
		IVP_Mindist md = (IVP_Mindist)this.get_synapse_mindist();
		md.hull_manager_is_reset(dt, center_dt);
	}

	public override void hull_limit_exceeded_event(IVP_Hull_Manager hull_manager, IVP_HTIME hull_intrusion_value)
	{
		IVP_Mindist md = (IVP_Mindist)this.get_synapse_mindist();
		md.mindist_hull_limit_exceeded_event(hull_intrusion_value);
	}

	public override void hull_manager_is_going_to_be_deleted_event(IVP_Hull_Manager hull_manager)
	{
		this.get_synapse_mindist().Delete();
	}
}

public unsafe partial class IVP_Mindist
{
	public IVP_Mindist(IVP_Environment my_env, IVP_Collision_Delegator del) : base(del)
	{
		ivp_serial = my_env.get_next_serial();
		recalc_time_stamp = 0;
		last_visited_triangle = null;
		my_env.get_statistic_manager().sum_of_mindists++;
		my_env.get_statistic_manager().mindists_generated++;
	}

	protected override void Destruct()
	{
		IVP_Environment l_environment = get_mindist_synapse(0).get_object().get_environment();
		l_environment.get_statistic_manager().sum_of_mindists--;
		l_environment.get_statistic_manager().mindists_deleted++;

		IVP_Mindist_Manager mm = l_environment.get_mindist_manager();
		IVP_Mindist md = (IVP_Mindist)this;
		if (is_in_phantom_set != IVP_FALSE)
		{
			IVP_Mindist_Manager.mindist_left_phantom(md);
		}

		switch (mindist_status)
		{
			case IVP_MD_EXACT:
				mm.remove_exact_mindist(md);
				break;
			case IVP_MD_HULL:
			case IVP_MD_HULL_RECURSIVE:
				mm.remove_hull_mindist(md);
				break;
			case IVP_MD_INVALID:
				mm.remove_invalid_mindist(md);
				break;

			case IVP_MD_UNINITIALIZED:
				break;
		}

		md.get_synapse(0).get_object().get_surface_manager().remove_reference_to_ledge(md.get_synapse(0).get_ledge());
		md.get_synapse(1).get_object().get_surface_manager().remove_reference_to_ledge(md.get_synapse(1).get_ledge());

		delegator.collision_is_going_to_be_deleted_event(this);

		base.Destruct();
	}

	public void init_mindist(IVP_Real_Object pop0, IVP_Real_Object pop1, IVP_Compact_Edge* e0, IVP_Compact_Edge* e1)
	{
		IVP_Synapse_Real syn0 = this.get_synapse(0);
		IVP_Synapse_Real syn1 = this.get_synapse(1);

		switch (pop1.get_type())
		{
			case IVP_POLYGON:
				syn1.init_synapse(this, pop1, e1, IVP_ST_POINT);
				pop1.get_surface_manager().add_reference_to_ledge(e1->get_compact_ledge());
				break;
			case IVP_BALL:
				if (pop0.get_type() == IVP_BALL)
				{
					if (pop0.ivp_serial < pop1.ivp_serial)
					{
						IVP_Synapse_Real synh; synh = syn0; syn0 = syn1; syn1 = synh;
					}
				}
				else
				{
					IVP_Synapse_Real synh; synh = syn0; syn0 = syn1; syn1 = synh;
				}
				syn1.init_synapse(this, pop1, e1, IVP_ST_BALL);
				break;
			default:
				throw ivp_fatal_error();
		}
		switch (pop0.get_type())
		{
			case IVP_POLYGON:
				syn0.init_synapse(this, pop0, e0, IVP_ST_POINT);
				pop0.get_surface_manager().add_reference_to_ledge(e0->get_compact_ledge());
				break;
			case IVP_BALL:
				syn0.init_synapse(this, pop0, e0, IVP_ST_BALL);
				break;
			default:
				throw ivp_fatal_error();
		}

		syn0.set_synapse_mindist(this);
		syn1.set_synapse_mindist(this);

		this.sum_extra_radius = pop0.get_extra_radius() + pop1.get_extra_radius();

		IVP_Mindist_Manager mm = pop0.get_environment().get_mindist_manager();

		if (pop0.get_controller_phantom() != null || pop1.get_controller_phantom() != null)
		{
			this.mindist_function = IVP_MF_PHANTOM;
			mm.insert_and_recalc_phantom_mindist(this);
		}
		else
		{
			mm.insert_and_recalc_exact_mindist(this);
		}
	}

	public virtual void exact_mindist_went_invalid(IVP_Mindist_Manager mm)
	{
		mm.remove_exact_mindist(this);
		mm.insert_invalid_mindist(this);
	}

	public void update_exact_mindist_events(IVP_BOOL allow_hull_conversion, IVP_MINDIST_EVENT_HINT event_hint)
	{
		IVP_Synapse_Real syn0 = get_sorted_synapse(0);
		IVP_Synapse_Real syn1 = get_sorted_synapse(1);
		IVP_Core core0 = syn0.get_core();
		IVP_Core core1 = syn1.get_core();
		IVP_Environment env = get_environment();

		IVP_Mindist_Event_Solver mim = new IVP_Mindist_Event_Solver();
		{
			mim.sum_max_surface_rot_speed = core0.max_surface_rot_speed + core1.max_surface_rot_speed;
			mim.worst_case_speed = mim.sum_max_surface_rot_speed + core0.current_speed + core1.current_speed + 2.0f * P_FLOAT_EPS;
		}

		if (this.index != IVP_U_MINLIST_UNUSED)
		{
			IVP_Time_Manager time_manager = env.get_time_manager();
			time_manager.remove_event(this);
			this.index = IVP_U_MINLIST_UNUSED;
		}

		{
			IVP_DOUBLE coll_dist = this.get_coll_dist();
			IVP_DOUBLE hull_check_len = coll_dist + env.get_delta_PSI_time() * mim.worst_case_speed * 2.1f;
			IVP_Mindist_Manager my_manager = env.get_mindist_manager();

			if (get_length() > hull_check_len)
			{
				if (allow_hull_conversion != IVP_FALSE)
				{
					my_manager.remove_exact_mindist(this);
					IVP_Mindist_Manager.insert_hull_mindist(this, get_length() - coll_dist);
				}
				return;
			}
		}

		{
			mim.projected_center_speed = core1.speed.dot_product(in contact_plane) - core0.speed.dot_product(in contact_plane);

			IVP_DOUBLE rot0_projected = contact_plane.dot_product(in core0.rotation_axis_world_space);
			rot0_projected *= rot0_projected;
			rot0_projected = IVP_Inline_Math.ivp_sqrtf(1.001f - rot0_projected) * core0.max_surface_rot_speed;

			IVP_DOUBLE rot1_projected = contact_plane.dot_product(in core1.rotation_axis_world_space);
			rot1_projected *= rot1_projected;
			rot1_projected = IVP_Inline_Math.ivp_sqrtf(1.001f - rot1_projected) * core1.max_surface_rot_speed;
			mim.max_coll_speed = rot0_projected + rot1_projected + mim.projected_center_speed;
			mim.t_now = env.get_current_time();
			mim.t_max = env.get_next_PSI_time();
		}

		IVP_DOUBLE len = get_length();

		if (mim.max_coll_speed < ivp_mindist_settings.speed_after_keeper_dist)
		{
			if (len < ivp_mindist_settings.keeper_dist)
			{
			}
			if (mim.max_coll_speed < P_DOUBLE_EPS)
			{
				return;
			}
		}

		IVP_DOUBLE d_time = mim.t_max - mim.t_now;
		IVP_DOUBLE d_len = d_time * mim.max_coll_speed;
		IVP_DOUBLE sec_dist = this.get_coll_dist() + d_len;

		if (len >= sec_dist)
		{
			return;
		}

		if (this.mindist_function == IVP_MF_PHANTOM)
		{
			return;
		}

		mim.mindist = this;
		mim.environment = env;

		if (coll_dist_selector > 0)
		{
			if (ivp_mindist_cxx.update_exact_mindist_events_count++ > 2)
			{
				coll_dist_selector -= 1;
				ivp_mindist_cxx.update_exact_mindist_events_count = 0;
			}
		}
		mim.calc_time_of_next_event();

		ref IVP_Time next_event = ref mim.event_time_out;

		if (mim.event_type_out != IVP_COLL_NONE)
		{
			if (next_event - mim.t_now < P_FLOAT_RES)
			{
				if (event_hint == IVP_EH_NOW)
				{
					next_event = mim.t_now;
				}
				else
				{
					IVP_DOUBLE mdist = len - ivp_mindist_settings.real_coll_dist;
					if ((event_hint == IVP_EH_BIG_DELAY) || ((int)mim.event_type_out & 0x0f) != 0)
					{
						if (mdist >= P_DOUBLE_RES)
						{
							next_event = env.get_current_time() + mdist / mim.worst_case_speed +
								(ivp_mindist_settings.event_queue_min_delta_time_base * 1e-4f) * env.get_delta_PSI_time();
						}
						else
						{
							next_event = env.get_current_time() + (ivp_mindist_settings.event_queue_min_delta_time_base * 1e-3f)
								* env.get_delta_PSI_time();
						}
					}
					else
					{
						if (mdist >= P_DOUBLE_RES)
						{
							next_event = env.get_current_time() + 0.1f * mdist / mim.worst_case_speed
								+ (ivp_mindist_settings.event_queue_min_delta_time_base * 1e-7f) * env.get_delta_PSI_time();
						}
						else
						{
							next_event = env.get_current_time() + (ivp_mindist_settings.event_queue_min_delta_time_base * 1e-5f)
								* env.get_delta_PSI_time();
						}
					}

					if (next_event - env.get_next_PSI_time() >= 0.0f)
						return;
				}
			}

			IVP_Time_Manager tm = env.get_time_manager();

			{
				IVP_FLOAT event_time = next_event - tm.base_time;
				this.index = (int)tm.min_hash.add(this, event_time);
			}

			this.coll_type = mim.event_type_out;
		}
	}

	protected internal void hull_manager_is_reset(IVP_FLOAT dt, IVP_FLOAT center_dt)
	{
		sum_angular_hull_time += dt - center_dt;
	}

	protected internal void mindist_hull_limit_exceeded_event(IVP_HTIME hull_intrusion_value)
	{
		if (mindist_status == IVP_MD_HULL_RECURSIVE)
		{
			IVP_Mindist_Recursive mr = (IVP_Mindist_Recursive)this;
			mr.rec_hull_limit_exceeded_event();
			return;
		}

		IVP_Synapse_Real syn0 = get_sorted_synapse(0);
		IVP_Synapse_Real syn1 = get_sorted_synapse(1);

		IVP_Real_Object obj0 = syn0.get_object();
		IVP_Real_Object obj1 = syn1.get_object();
		IVP_Hull_Manager m0 = obj0.get_hull_manager();
		IVP_Hull_Manager m1 = obj1.get_hull_manager();

		IVP_Core core0 = obj0.get_core();

		IVP_Core core1 = obj1.get_core();

		IVP_Time current_time = obj0.get_environment().get_current_time();
		IVP_U_Point center0 = default; core0.inline_calc_at_position(current_time, ref center0);
		IVP_U_Point center1 = default; core1.inline_calc_at_position(current_time, ref center1);

		IVP_U_Point diff = default; diff.subtract(in center0, in center1);
		IVP_DOUBLE qdistance = diff.quad_length();

		IVP_DOUBLE speed0 = core0.current_speed + core0.max_surface_rot_speed + P_DOUBLE_EPS;
		IVP_DOUBLE speed1 = core1.current_speed + core1.max_surface_rot_speed + P_DOUBLE_EPS;
		IVP_DOUBLE speed = speed0 + speed1;

		if (disable_halfspace_optimization == IVP_FALSE)
		{
			IVP_DOUBLE new_contact_dot_diff_center = diff.dot_product(in contact_plane);
			IVP_DOUBLE delta_center_distance = contact_dot_diff_center - new_contact_dot_diff_center;

			IVP_DOUBLE current_angular_hull_time_0 = m0.get_angular_hull_time(current_time);
			IVP_DOUBLE current_angular_hull_time_1 = m1.get_angular_hull_time(current_time);

			IVP_DOUBLE sum_angular = current_angular_hull_time_0 + current_angular_hull_time_1;
			IVP_DOUBLE angular_movement = sum_angular - this.sum_angular_hull_time;

			IVP_DOUBLE estimated_distance = this.get_length() - angular_movement - delta_center_distance + hull_intrusion_value;
			const IVP_DOUBLE look_ahead_factor = 6.0f;

			if (estimated_distance > speed * obj0.get_environment().get_delta_PSI_time() * look_ahead_factor)
			{
				this.sum_angular_hull_time = sum_angular;
				this.contact_dot_diff_center = new_contact_dot_diff_center;
				this.len_numerator = estimated_distance - hull_intrusion_value;

				IVP_DOUBLE dist_factor = estimated_distance / speed;
				IVP_DOUBLE dist0 = dist_factor * speed0;
				IVP_DOUBLE dist1 = dist_factor * speed1;

				syn0.get_hull_manager().update_synapse(syn0, current_time, dist0);
				syn1.get_hull_manager().update_synapse(syn1, current_time, dist1);
				return;
			}
		}

		IVP_Mindist_Manager mgr = obj0.get_environment().get_mindist_manager();
		mgr.remove_hull_mindist(this);

		if (this.mindist_function != IVP_MF_PHANTOM)
		{
			mgr.insert_and_recalc_exact_mindist(this);
		}
		else
		{
			mgr.insert_and_recalc_phantom_mindist(this);
		}
	}

	public void create_cp_in_advance_pretension(IVP_Real_Object robject, float gap_len)
	{
		IVP_Synapse_Friction old_fr_syn = robject.get_first_friction_synapse();
		if (old_fr_syn != null)
		{
			robject.environment.sim_unit_mem.start_memory_transaction();

			IVP_Friction_System associated_fs = null;
			IVP_BOOL success = IVP_FALSE;
			IVP_Simulation_Unit sim_unit_not_destroy = null;
			IVP_BOOL call_recalc_svals = IVP_TRUE;

			IVP_Contact_Point new_cp = try_to_generate_managed_friction(ref associated_fs, ref success, sim_unit_not_destroy, call_recalc_svals);

			if (success == IVP_TRUE)
			{
				IVP_Contact_Point old_cp = old_fr_syn.get_contact_point();
				IVP_Time old_time = old_cp.last_time_of_recalc_friction_s_vals;
				old_cp.last_time_of_recalc_friction_s_vals = robject.environment.get_current_time();
				old_cp.recalc_friction_s_vals();

				new_cp.now_friction_pressure = old_cp.now_friction_pressure;
				old_cp.now_friction_pressure = 0.0f;
				new_cp.last_gap_len = gap_len;
				new_cp.last_time_of_recalc_friction_s_vals = old_time;
				old_cp.last_time_of_recalc_friction_s_vals = old_time;

				IVP_U_Float_Point world_friction_vec = default;
				world_friction_vec.set_multiple(in old_cp.tmp_contact_info.span_friction_v[0], old_cp.span_friction_s[0]);
				world_friction_vec.add_multiple(in old_cp.tmp_contact_info.span_friction_v[1], old_cp.span_friction_s[1]);

				float s1, s2;
				s1 = new_cp.tmp_contact_info.span_friction_v[0].dot_product(in world_friction_vec);
				s2 = new_cp.tmp_contact_info.span_friction_v[1].dot_product(in world_friction_vec);
				new_cp.span_friction_s[0] = s1;
				new_cp.span_friction_s[1] = s2;
			}

			robject.environment.sim_unit_mem.end_memory_transaction();
		}
	}

	public override void simulate_time_event(IVP_Environment env)
	{
		IVP_Mindist l_mindist = this;

		l_mindist.recalc_mindist();

		if (l_mindist.recalc_result == IVP_MDRR_OK)
		{
			if (((int)l_mindist.coll_type & 0x0f) == 0)
			{
				IVP_FLOAT md_len = l_mindist.get_length();
				IVP_FLOAT sec_dist = this.get_coll_dist() + ivp_mindist_settings.mindist_change_force_dist;
				if (md_len < sec_dist)
				{
					ivp_mindist_cxx.current_impact_mindist = l_mindist;
					l_mindist.do_impact();
					ivp_mindist_cxx.current_impact_mindist = null;
					if (ivp_mindist_cxx.delete_after_impact != null)
					{
						IVP_Collision dropped = ivp_mindist_cxx.delete_after_impact;
						ivp_mindist_cxx.delete_after_impact = null;
						dropped.Delete();
					}
				}
				else
				{
					l_mindist.update_exact_mindist_events(IVP_FALSE, IVP_EH_BIG_DELAY);
				}
			}
			else
			{
				l_mindist.update_exact_mindist_events(IVP_FALSE, IVP_EH_SMALL_DELAY);
			}
		}
	}
}

public unsafe partial class IVP_Mindist_Manager
{
	public static void create_exact_mindists(IVP_Real_Object pop0, IVP_Real_Object pop1,
		IVP_DOUBLE scan_radius,
		IVP_U_FVector<IVP_Collision> mindists,
		IVP_Compact_Ledge* single_ledge0, IVP_Compact_Ledge* single_ledge1,
		IVP_Compact_Ledge* root_ledge0, IVP_Compact_Ledge* root_ledge1,
		IVP_Collision_Delegator oo_watcher)
	{
		IVP_Environment env = pop0.get_environment();
		IVP_Vector_of_Ledges_256 ledges0 = new IVP_Vector_of_Ledges_256();
		IVP_Vector_of_Ledges_256 ledges1 = new IVP_Vector_of_Ledges_256();

		if (single_ledge0 == null)
		{
			IVP_DOUBLE search_radius_0;
			IVP_U_Point visitor_position_os0 = default;
			IVP_Core core1 = pop1.get_core();
			IVP_U_Point pos1 = default; core1.inline_calc_at_position(env.get_current_time(), ref pos1);
			search_radius_0 = core1.upper_limit_radius + pop0.get_extra_radius() + scan_radius;
			IVP_Cache_Object cache0 = pop0.get_cache_object_no_lock();
			cache0.m_world_f_object.vimult4(in pos1, ref visitor_position_os0);
			pop0.get_surface_manager().get_all_ledges_within_radius(in visitor_position_os0, search_radius_0, root_ledge0, null, single_ledge1, ledges0);
		}
		else
		{
			ledges0.add(single_ledge0);
		}

		if (single_ledge1 == null)
		{
			IVP_DOUBLE search_radius_1;
			IVP_U_Point visitor_position_os1 = default;
			IVP_Core core0 = pop0.get_core();
			IVP_U_Point pos0 = default; core0.inline_calc_at_position(env.get_current_time(), ref pos0);
			search_radius_1 = core0.upper_limit_radius + pop1.get_extra_radius() + scan_radius;
			IVP_Cache_Object cache1 = pop1.get_cache_object_no_lock();
			cache1.m_world_f_object.vimult4(in pos0, ref visitor_position_os1);
			pop1.get_surface_manager().get_all_ledges_within_radius(in visitor_position_os1, search_radius_1, root_ledge1, null, single_ledge0, ledges1);
		}
		else
		{
			ledges1.add(single_ledge1);
		}

		Span<short> a_buffer = stackalloc short[1024];
		int buffer_size = 1024;

		{
			int ref_size = ledges0.len() * ledges1.len() + mindists.len() + 1;
			ref_size <<= 1;
			while (buffer_size > ref_size) buffer_size >>= 1;
		}

		IVP_Diff_Hash<ivp_mindist_cxx.IVP_MM_CMP, IVP_Collision, ivp_mindist_cxx.IVP_MM_CMP_Key> diff_hash =
			new IVP_Diff_Hash<ivp_mindist_cxx.IVP_MM_CMP, IVP_Collision, ivp_mindist_cxx.IVP_MM_CMP_Key>(mindists, a_buffer, buffer_size, null);
		ivp_mindist_cxx.IVP_Vector_of_Collisions_128 new_collisions = new ivp_mindist_cxx.IVP_Vector_of_Collisions_128();

		for (int i = ledges0.len() - 1; i >= 0; i--)
		{
			IVP_Compact_Ledge* l0 = ledges0.element_at(i);
			IVP_Compact_Triangle* tri0 = l0->get_first_triangle();
			ivp_mindist_cxx.IVP_MM_CMP_Key key = new ivp_mindist_cxx.IVP_MM_CMP_Key(); key.ledge[0] = (nint)l0; key.@object[0] = pop0;

			for (int j = ledges1.len() - 1; j >= 0; j--)
			{
				IVP_Compact_Ledge* l1 = ledges1.element_at(j);
				key.ledge[1] = (nint)l1; key.@object[1] = pop1;

				if (diff_hash.check_element(key, null) != null)
				{
					continue;
				}

				IVP_Mindist new_mindist;
				if (l0->is_terminal() == IVP_FALSE || l1->is_terminal() == IVP_FALSE)
				{
					new_mindist = new IVP_Mindist_Recursive(env, oo_watcher);
				}
				else
				{
					new_mindist = new IVP_Mindist(env, oo_watcher);
				}
				IVP_Compact_Triangle* tri1 = l1->get_first_triangle();
				new_mindist.init_mindist(pop0, pop1, tri0->get_first_edge(), tri1->get_first_edge());
				new_collisions.add(new_mindist);
			}
		}
		{
			for (int x = mindists.len() - 1; x >= diff_hash.n_found_objects; x--)
			{
				IVP_Collision c = mindists.element_at(x);
				c.Delete();
			}
		}
		{
			for (int x = new_collisions.len() - 1; x >= 0; x--)
			{
				IVP_Collision c = new_collisions.element_at(x);
				mindists.add(c);
			}
		}
	}

	public void insert_exact_mindist(IVP_Mindist new_mindist)
	{
		new_mindist.mindist_status = IVP_MD_EXACT;

		new_mindist.next = this.exact_mindists;
		new_mindist.prev = null;

		if (new_mindist.next != null)
		{
			new_mindist.next.prev = new_mindist;
		}
		this.exact_mindists = new_mindist;

		IVP_Synapse_Real syn0 = new_mindist.get_synapse(0);
		IVP_Synapse_Real syn1 = new_mindist.get_synapse(1);

		syn0.insert_exact_synapse_in_object();
		syn1.insert_exact_synapse_in_object();

		if ((syn0.get_core().car_wheel != null || syn1.get_core().car_wheel != null))
		{
			wheel_look_ahead_mindists.add(new_mindist);
		}
	}

	public void insert_invalid_mindist(IVP_Mindist new_mindist)
	{
		new_mindist.mindist_status = IVP_MD_INVALID;

		new_mindist.next = this.invalid_mindists;
		new_mindist.prev = null;

		if (new_mindist.next != null)
		{
			new_mindist.next.prev = new_mindist;
		}
		this.invalid_mindists = new_mindist;
		new_mindist.get_synapse(0).insert_invalid_synapse_in_object();
		new_mindist.get_synapse(1).insert_invalid_synapse_in_object();
	}

	public void insert_and_recalc_exact_mindist(IVP_Mindist new_mindist)
	{
		new_mindist.mindist_status = IVP_MD_EXACT;

		new_mindist.next = this.exact_mindists;
		new_mindist.prev = null;

		if (new_mindist.next != null)
		{
			new_mindist.next.prev = new_mindist;
		}

		IVP_Synapse_Real syn0 = new_mindist.get_synapse(0);
		IVP_Synapse_Real syn1 = new_mindist.get_synapse(1);

		syn0.insert_exact_synapse_in_object();
		syn1.insert_exact_synapse_in_object();

		this.exact_mindists = new_mindist;
		new_mindist.recalc_mindist();

		if ((syn0.get_core().car_wheel != null || syn1.get_core().car_wheel != null))
		{
			wheel_look_ahead_mindists.add(new_mindist);
		}

		if (new_mindist.recalc_result == IVP_MDRR_OK)
		{
			IVP_Core core0 = new_mindist.get_synapse(0).l_obj.physical_core;
			IVP_Core core1 = new_mindist.get_synapse(1).l_obj.physical_core;
			IVP_Movement_Type allow_hull_bit;
			allow_hull_bit = (IVP_Movement_Type)((core0.movement_state) | (core1.movement_state));
			IVP_BOOL allow_hull_conversion;
			if (allow_hull_bit >= IVP_MT_GET_MINDIST)
			{
				allow_hull_conversion = IVP_FALSE;
			}
			else
			{
				allow_hull_conversion = IVP_TRUE;
			}
			new_mindist.update_exact_mindist_events(allow_hull_conversion, IVP_EH_NOW);
		}
		else
		{
			new_mindist.exact_mindist_went_invalid(this);
		}
	}

	public void insert_and_recalc_phantom_mindist(IVP_Mindist new_mindist)
	{
		new_mindist.recalc_invalid_mindist();

		IVP_FLOAT uncertanty;
		if (new_mindist.recalc_result == IVP_MDRR_OK)
		{
			if (new_mindist.get_length() > 0.0f)
			{
				if (new_mindist.is_in_phantom_set != IVP_FALSE)
				{
					mindist_left_phantom(new_mindist);
				}
				insert_exact_mindist(new_mindist);
				new_mindist.update_exact_mindist_events(IVP_TRUE, IVP_EH_BIG_DELAY);

				return;
			}
			uncertanty = -new_mindist.get_length();
		}
		else
		{
			uncertanty = new_mindist.sum_extra_radius;
		}

		IVP_BOOL full_collision = IVP_FALSE;
		{
			IVP_Synapse_Real syn = new_mindist.get_synapse(0);
			IVP_Real_Object obj = syn.l_obj;
			IVP_Controller_Phantom cp = obj.get_controller_phantom();
			if (cp != null)
			{
				uncertanty += cp.exit_policy_extra_radius;
				full_collision = cp.full_collision;
			}
			else
			{
				IVP_Synapse_Real syn2 = new_mindist.get_synapse(1);
				IVP_Real_Object obj2 = syn2.l_obj;
				IVP_Controller_Phantom cp2 = obj2.get_controller_phantom();
				if (cp2 != null)
				{
					uncertanty += cp2.exit_policy_extra_radius;
					full_collision = cp2.full_collision;
				}
			}
		}
		insert_lazy_hull_mindist(new_mindist, uncertanty);
		if (full_collision == IVP_TRUE)
		{
			if (new_mindist.is_recursive() != IVP_FALSE)
			{
				((IVP_Mindist_Recursive)new_mindist).exact_phantom_mindist_went_invalid(this);
				return;
			}
		}
		else if (new_mindist.is_in_phantom_set != IVP_FALSE)
		{
			return;
		}
		mindist_entered_phantom(new_mindist);
	}

	public void recheck_ov_element(IVP_Real_Object @object)
	{
		ivp_mindist_cxx.IVP_Vector_of_OV_Elements_128 colliding_elements = new ivp_mindist_cxx.IVP_Vector_of_OV_Elements_128();

		IVP_OV_Element elem = @object.get_ov_element();

		if (elem == null)
			return;

		IVP_Core core = @object.get_core();
		ref readonly IVP_U_Point object_position = ref core.get_position_PSI();

		environment.ov_tree_manager.remove_ov_element(elem);

		environment.get_statistic_manager().range_world_exceeded++;

		elem.center.set(in object_position);

		IVP_DOUBLE radius;

		IVP_Hull_Manager hm = @object.get_hull_manager();

		if (scanning_universe == IVP_FALSE)
		{
			IVP_DOUBLE hull_time = environment.range_manager.get_coll_range_in_world(@object);
			IVP_DOUBLE real_check_sphere = hull_time + core.upper_limit_radius;

			IVP_Universe_Manager um = environment.get_universe_manager();
			if (um != null)
			{
				IVP_Movement_Type mt = @object.get_movement_state();
				if (IVP_MTIS_CAN_COLLIDE(mt) != 0)
				{
					scanning_universe = IVP_TRUE;
					um.ensure_objects_in_environment(@object, ref elem.center, real_check_sphere);
					scanning_universe = IVP_FALSE;
				}
			}
			radius = environment.ov_tree_manager.insert_ov_element(elem, real_check_sphere, real_check_sphere, colliding_elements);

			IVP_DOUBLE real_hull_time = radius - core.upper_limit_radius;
			elem.add_to_hull_manager(hm, real_hull_time);
		}
		else
		{
			IVP_DOUBLE real_check_sphere = core.upper_limit_radius;
			radius = environment.ov_tree_manager.insert_ov_element(elem, real_check_sphere, real_check_sphere, null);
			IVP_DOUBLE real_hull_time = P_DOUBLE_EPS;
			elem.add_to_hull_manager(hm, real_hull_time);
			return;
		}

		IVP_Collision_Filter coll_filter = environment.get_collision_filter();

		Span<short> a_buffer = stackalloc short[1024];
		int buffer_size = 1024;
		{
			int ref_size = elem.collision_fvector.len() + colliding_elements.len() + 1;
			ref_size <<= 2;
			while (buffer_size > ref_size) buffer_size >>= 1;
		}
		IVP_Diff_Hash<ivp_mindist_cxx.IVP_OO_CMP, IVP_Collision, IVP_Real_Object> diff_hash =
			new IVP_Diff_Hash<ivp_mindist_cxx.IVP_OO_CMP, IVP_Collision, IVP_Real_Object>(elem.collision_fvector, a_buffer, buffer_size, @object);

		IVP_Vector_of_Objects_128 new_objects = new IVP_Vector_of_Objects_128();

		{
			for (int i = colliding_elements.len() - 1; i >= 0; i--)
			{
				IVP_OV_Element el = colliding_elements.element_at(i);

				IVP_Real_Object obj0 = @object;
				IVP_Real_Object obj1 = el.real_object;
				if (IVP_MTIS_CAN_COLLIDE(obj0.get_movement_state()) == 0 && IVP_MTIS_CAN_COLLIDE(obj1.get_movement_state()) == 0)
				{
					continue;
				}
				if (obj0.friction_core == obj1.friction_core)
					continue;

				if ((obj0.get_core().pinned != IVP_FALSE && obj1.get_core().pinned != IVP_FALSE) ||
					(obj0.get_core().pinned != IVP_FALSE && obj1.get_core().physical_unmoveable != IVP_FALSE) ||
					(obj0.get_core().physical_unmoveable != IVP_FALSE && obj1.get_core().pinned != IVP_FALSE))
					continue;

				if (coll_filter.check_objects_for_collision_detection(obj0, obj1) == IVP_FALSE) continue;
				if (diff_hash.check_element(obj1, obj0) != null)
				{
					continue;
				}
				new_objects.add(obj1);
			}
		}
		{
			for (int x = elem.collision_fvector.len() - 1; x >= diff_hash.n_found_objects; x--)
			{
				IVP_Collision c = elem.collision_fvector.element_at(x);
				if (ivp_mindist_cxx.ivp_holds_impact_mindist(c) != IVP_FALSE)
				{
					ivp_mindist_cxx.delete_after_impact = c;
					continue;
				}
				c.Delete();
			}
		}
		{
			for (int x = new_objects.len() - 1; x >= 0; x--)
			{
				IVP_Real_Object obj1 = new_objects.element_at(x);
				for (int k = environment.collision_delegator_roots.len() - 1; k >= 0; k--)
				{
					IVP_Collision_Delegator_Root cdr = environment.collision_delegator_roots.element_at(k);
					IVP_Collision coll = cdr.delegate_collisions_for_object(@object, obj1);
					if (coll != null) break;
				}
			}
		}
	}

	public void enable_collision_detection_for_object(IVP_Real_Object @object)
	{
		if (@object.ov_element != null) @object.ov_element.Delete();
		@object.ov_element = null;
		@object.ov_element = new IVP_OV_Element(@object);
		recheck_ov_element(@object);
	}

	public void recalc_all_exact_mindists_events()
	{
		IVP_Mindist mdist, mdist_next;

		for (mdist = this.exact_mindists; mdist != null; mdist = mdist_next)
		{
			mdist_next = mdist.next;
			mdist.update_exact_mindist_events(IVP_TRUE, IVP_EH_SMALL_DELAY);
		}
	}

	public void recalc_all_exact_wheel_mindist()
	{
		for (int i = wheel_look_ahead_mindists.len() - 1; i >= 0; i--)
		{
			IVP_Mindist mdist = wheel_look_ahead_mindists.element_at(i);

			this.recalc_exact_mindist(mdist);

			IVP_Synapse_Real syn0 = mdist.get_sorted_synapse(0);
			IVP_Synapse_Real syn1 = mdist.get_sorted_synapse(1);

			if (syn0.get_status() != IVP_ST_BALL)
			{
				IVP_Synapse_Real temp = syn0;
				syn0 = syn1;
				syn1 = temp;
			}

			if (syn1.get_edge() == mdist.last_visited_triangle)
				continue;

			if ((syn1.get_status() == IVP_ST_TRIANGLE) && (syn0.get_status() == IVP_ST_BALL))
			{
				IVP_FLOAT md_len = mdist.get_length();
				if (md_len < ivp_mindist_settings.max_distance_for_friction)
				{
					if (syn1.get_ledge()->is_terminal() != IVP_FALSE)
					{
						mdist.create_cp_in_advance_pretension(syn0.l_obj, md_len);

						mdist.last_visited_triangle = syn1.get_edge();
					}
				}
			}
		}
	}

	public void recalc_all_exact_mindists()
	{
		IVP_Mindist mdist, mdist_next;
		for (mdist = this.exact_mindists; mdist != null; mdist = mdist_next)
		{
			mdist_next = mdist.next;
			this.recalc_exact_mindist(mdist);
		}
	}

	public void remove_exact_mindist(IVP_Mindist del_mindist)
	{
		if (del_mindist.index != IVP_U_MINLIST_UNUSED)
		{
			IVP_Time_Manager time_manager = environment.get_time_manager();
			time_manager.remove_event(del_mindist);
			del_mindist.index = IVP_U_MINLIST_UNUSED;
		}

		if (del_mindist.next != null)
		{
			del_mindist.next.prev = del_mindist.prev;
		}
		if (del_mindist.prev != null)
		{
			del_mindist.prev.next = del_mindist.next;
		}
		else
		{
			this.exact_mindists = del_mindist.next;
		}

		del_mindist.get_synapse(0).remove_exact_synapse_from_object();
		del_mindist.get_synapse(1).remove_exact_synapse_from_object();

		int i = wheel_look_ahead_mindists.index_of(del_mindist);
		if (i >= 0)
		{
			wheel_look_ahead_mindists.remove_at_and_allow_resort(i);
		}
	}

	public void remove_invalid_mindist(IVP_Mindist del_mindist)
	{
		if (del_mindist.next != null)
		{
			del_mindist.next.prev = del_mindist.prev;
		}
		if (del_mindist.prev != null)
		{
			del_mindist.prev.next = del_mindist.next;
		}
		else
		{
			this.invalid_mindists = del_mindist.next;
		}
		del_mindist.get_synapse(0).remove_invalid_synapse_from_object();
		del_mindist.get_synapse(1).remove_invalid_synapse_from_object();
	}

	public void remove_hull_mindist(IVP_Mindist del_mindist)
	{
		IVP_Synapse_Real syn0 = del_mindist.get_synapse(0);
		IVP_Synapse_Real syn1 = del_mindist.get_synapse(1);
		syn0.get_hull_manager().remove_synapse(syn0);
		syn1.get_hull_manager().remove_synapse(syn1);
	}

	public static void insert_hull_mindist(IVP_Mindist md, IVP_HTIME hull_time0, IVP_HTIME hull_time1)
	{
		md.mindist_status = IVP_MD_HULL;

		IVP_Synapse_Real syn0 = md.get_synapse(0);
		IVP_Synapse_Real syn1 = md.get_synapse(1);

		IVP_DOUBLE center0 = syn0.insert_in_hull_manager(hull_time0);
		IVP_DOUBLE center1 = syn1.insert_in_hull_manager(hull_time1);
		md.sum_angular_hull_time = center0 + center1;
	}

	public static void insert_hull_mindist(IVP_Mindist md, IVP_HTIME hull_time)
	{
		IVP_Real_Object obj0 = md.get_synapse(0).l_obj;
		IVP_Real_Object obj1 = md.get_synapse(1).l_obj;

		if (IVP_MTIS_IS_MOVING(obj0.get_movement_state()) == 0)
		{
			insert_hull_mindist(md, 0.0f, hull_time);
		}
		else if (IVP_MTIS_IS_MOVING(obj1.get_movement_state()) == 0)
		{
			insert_hull_mindist(md, hull_time, 0.0f);
		}
		else
		{
			IVP_Core core0 = obj0.get_core();
			IVP_Core core1 = obj1.get_core();

			IVP_FLOAT speed0 = core0.max_surface_rot_speed + core0.current_speed + P_FLOAT_EPS;
			IVP_FLOAT speed1 = core1.max_surface_rot_speed + core1.current_speed + P_FLOAT_EPS;
			IVP_FLOAT speed_corr_0 = speed0 + 0.1f * speed1;
			IVP_FLOAT speed_corr_1 = speed1 + 0.1f * speed0;
			IVP_FLOAT sum_speed = speed_corr_0 + speed_corr_1;
			IVP_FLOAT factor = hull_time / sum_speed;
			insert_hull_mindist(md, factor * speed_corr_0, factor * speed_corr_1);
		}
	}

	public static void insert_lazy_hull_mindist(IVP_Mindist md, IVP_HTIME hull_time0, IVP_HTIME hull_time1)
	{
		md.mindist_status = IVP_MD_HULL;

		md.get_synapse(0).insert_lazy_in_hull_manager(hull_time0);
		md.get_synapse(1).insert_lazy_in_hull_manager(hull_time1);
	}

	public static void insert_lazy_hull_mindist(IVP_Mindist md, IVP_HTIME hull_time)
	{
		IVP_Real_Object obj0 = md.get_synapse(0).l_obj;
		IVP_Real_Object obj1 = md.get_synapse(1).l_obj;

		if (IVP_MTIS_IS_MOVING(obj0.get_movement_state()) == 0)
		{
			insert_lazy_hull_mindist(md, P_FLOAT_EPS, hull_time);
		}
		else if (IVP_MTIS_IS_MOVING(obj1.get_movement_state()) == 0)
		{
			insert_lazy_hull_mindist(md, hull_time, P_FLOAT_EPS);
		}
		else
		{
			IVP_Core core0 = obj0.get_core();
			IVP_Core core1 = obj1.get_core();

			IVP_FLOAT speed0 = core0.max_surface_rot_speed + core0.current_speed + P_FLOAT_EPS;
			IVP_FLOAT speed1 = core1.max_surface_rot_speed + core1.current_speed + P_FLOAT_EPS;
			IVP_FLOAT speed_corr_0 = speed0 + 0.1f * speed1;
			IVP_FLOAT speed_corr_1 = speed1 + 0.1f * speed0;
			IVP_FLOAT sum_speed = speed_corr_0 + speed_corr_1;
			IVP_FLOAT factor = hull_time / sum_speed;
			insert_lazy_hull_mindist(md, factor * speed_corr_0, factor * speed_corr_1);
		}
	}

	public static void mindist_entered_phantom(IVP_Mindist mdist)
	{
		if (mdist.is_in_phantom_set == IVP_FALSE)
		{
			mdist.is_in_phantom_set = IVP_TRUE;
			mdist.disable_halfspace_optimization = IVP_TRUE;
			{
				IVP_Real_Object obj0 = mdist.get_synapse(0).get_object();
				{
					IVP_Controller_Phantom cp0 = obj0.get_controller_phantom();
					if (cp0 != null) cp0.mindist_entered_volume(mdist);
				}
			}
			{
				IVP_Real_Object obj1 = mdist.get_synapse(1).get_object();
				{
					IVP_Controller_Phantom cp1 = obj1.get_controller_phantom();
					if (cp1 != null) cp1.mindist_entered_volume(mdist);
				}
			}
		}
	}

	public static void mindist_left_phantom(IVP_Mindist mdist)
	{
		if (mdist.is_in_phantom_set != IVP_FALSE)
		{
			mdist.disable_halfspace_optimization = IVP_FALSE;
			mdist.is_in_phantom_set = IVP_FALSE;
			{
				IVP_Synapse_Real syn0 = mdist.get_synapse(0);
				IVP_Controller_Phantom cp0 = syn0.get_object().get_controller_phantom();
				if (cp0 != null) cp0.mindist_left_volume(mdist);
			}
			{
				IVP_Synapse_Real syn1 = mdist.get_synapse(1);
				IVP_Controller_Phantom cp1 = syn1.get_object().get_controller_phantom();
				if (cp1 != null) cp1.mindist_left_volume(mdist);
			}
		}
	}

	public IVP_Mindist_Manager(IVP_Environment i_env)
	{
		scanning_universe = IVP_FALSE;
		environment = null;
		exact_mindists = null;
		invalid_mindists = null;
		this.environment = i_env;
	}

	protected virtual void Destruct()
	{
		IVP_Mindist mdist, mdist_next;

		for (mdist = this.exact_mindists; mdist != null; mdist = mdist_next)
		{
			mdist_next = mdist.next;
			mdist.Delete();
		}

		for (mdist = this.invalid_mindists; mdist != null; mdist = mdist_next)
		{
			mdist_next = mdist.next;
			mdist.Delete();
		}
	}

	public void recalc_exact_mindist(IVP_Mindist mdist)
	{
		mdist.recalc_mindist();
		if (mdist.mindist_function == IVP_MF_COLLISION)
		{
			if (mdist.recalc_result == IVP_MDRR_OK)
			{
				return;
			}
			mdist.exact_mindist_went_invalid(this);
			return;
		}

		IVP_FLOAT uncertanty;

		if (mdist.recalc_result == IVP_MDRR_OK)
		{
			if (mdist.get_length() > 0.0f)
			{
				if (mdist.is_in_phantom_set != IVP_FALSE)
				{
					mindist_left_phantom(mdist);
				}
				return;
			}
			uncertanty = -mdist.get_length();
		}
		else
		{
			uncertanty = mdist.sum_extra_radius;
		}

		IVP_Real_Object obj0 = mdist.get_synapse(0).get_object();
		IVP_Real_Object obj1 = mdist.get_synapse(1).get_object();

		if (obj0.get_controller_phantom() != null && obj1.get_controller_phantom() != null)
		{
			return;
		}

		IVP_BOOL full_collision;
		if (obj0.get_controller_phantom() != null)
		{
			uncertanty += obj0.get_controller_phantom().exit_policy_extra_radius;
			full_collision = obj0.get_controller_phantom().full_collision;
		}
		else
		{
			uncertanty += obj1.get_controller_phantom().exit_policy_extra_radius;
			full_collision = obj1.get_controller_phantom().full_collision;
		}

		if (mdist.is_recursive() == IVP_FALSE)
		{
			if (mdist.is_in_phantom_set == IVP_FALSE)
			{
				mindist_entered_phantom(mdist);
				this.remove_exact_mindist(mdist);
				insert_lazy_hull_mindist(mdist, uncertanty);
			}
		}
		else if (full_collision == IVP_TRUE)
		{
			mdist.exact_mindist_went_invalid(this);
		}
		else
		{
			if (mdist.is_in_phantom_set == IVP_FALSE)
			{
				mindist_entered_phantom(mdist);
				this.remove_exact_mindist(mdist);
				insert_lazy_hull_mindist(mdist, uncertanty);
			}
		}
	}
}
