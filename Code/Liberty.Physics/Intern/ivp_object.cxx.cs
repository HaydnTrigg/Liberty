
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Liberty.Physics;

public unsafe partial class IVP_Real_Object
{
	public void change_mass(IVP_FLOAT new_mass)
	{
		this.get_core().set_mass(new_mass);
	}

	public void enable_collision_detection(IVP_BOOL enable)
	{
		if (enable != IVP_FALSE)
		{
			if (this.flags.collision_detection_enabled == IVP_FALSE)
			{
				get_environment().get_mindist_manager().enable_collision_detection_for_object(this);
				this.flags.collision_detection_enabled = IVP_TRUE;
			}
		}
		else
		{
			if (this.flags.collision_detection_enabled != IVP_FALSE)
			{
				this.ov_element?.Delete(); this.ov_element = null;
				this.flags.collision_detection_enabled = IVP_FALSE;
				unlink_contact_points(IVP_TRUE);
			}
		}
	}

	public void ensure_in_simulation_now()
	{
		if (this.physical_core.movement_state == IVP_MT_NOT_SIM)
		{
			this.revive_object_for_simulation();
		}
	}

	public virtual void set_new_m_object_f_core(in IVP_U_Matrix new_m_object_f_core)
	{
		IVP_U_Matrix new_m_core_f_object = default; new_m_core_f_object.set_transpose(in new_m_object_f_core);
		IVP_Anchor a;
		for (a = anchors; a != null; a = a.anchor_next_in_object)
		{
			new_m_core_f_object.vmult4(in a.object_pos, ref a.core_pos);
		}
		if (new_m_core_f_object.vv.quad_length() < P_RES_EPS * P_RES_EPS)
		{
			flags.shift_core_f_object_is_zero = IVP_TRUE;
			shift_core_f_object.set_to_zero();
		}
		else
		{
			shift_core_f_object.set(in new_m_core_f_object.vv);
			flags.shift_core_f_object_is_zero = IVP_FALSE;
		}
		ref readonly IVP_U_Matrix m = ref new_m_object_f_core;
		if (m.get_elem(0, 0) == 1.0f && m.get_elem(1, 1) == 1.0f && m.get_elem(2, 2) == 1.0f)
		{
			NativeMemory.Free(q_core_f_object); q_core_f_object = null;
		}
		else
		{
			if (q_core_f_object == null) q_core_f_object = (IVP_U_Quat*)NativeMemory.AllocZeroed((nuint)sizeof(IVP_U_Quat));
			q_core_f_object->set_quaternion(in new_m_core_f_object);
			q_core_f_object->normize_quat();
		}
		if (cache_object != null)
		{
			IVP_Cache_Object_Manager.invalid_cache_object(this);
		}
	}

	protected virtual void set_new_quat_object_f_core(in IVP_U_Quat new_quat_object_f_core, in IVP_U_Point trans_object_f_core)
	{
		IVP_U_Matrix m = default;
		new_quat_object_f_core.set_matrix(ref m);
		m.vv.set(in trans_object_f_core);
		set_new_m_object_f_core(in m);
	}

	internal void update_exact_mindist_events_of_object()
	{
		IVP_Synapse_Real syn, syn_next;
		for (syn = this.get_first_exact_synapse(); syn != null; syn = syn_next)
		{
			syn_next = syn.get_next();
			IVP_Mindist mindist = syn.get_mindist();
			IVP_Core core0 = mindist.get_synapse(0).get_object().physical_core;
			IVP_Core core1 = mindist.get_synapse(1).get_object().physical_core;
			if (core0.mindist_event_already_done != core1.mindist_event_already_done)
			{
				mindist.recalc_mindist();
				if (mindist.recalc_result == IVP_MDRR_OK)
				{
					mindist.update_exact_mindist_events(IVP_FALSE, IVP_EH_BIG_DELAY);
				}
			}
		}
	}

	public IVP_BOOL disable_simulation()
	{
		IVP_Core core = get_core();
		if (core.physical_unmoveable != IVP_FALSE)
		{
			return IVP_TRUE;
		}
		if (core.is_in_wakeup_vec != IVP_FALSE)
		{
			core.environment.remove_revive_core(core);
		}

		if (core.movement_state < IVP_MT_NOT_SIM)
		{
			for (int c = core.objects.len() - 1; c >= 0; c--)
			{
				IVP_Real_Object r_obj = core.objects.element_at(c);

				r_obj.unlink_contact_points(IVP_TRUE);
			}

			core.q_world_f_core_calm_reference[0].set(in core.q_world_f_core_next_psi);
			core.position_world_f_core_calm_reference[0].set(in core.pos_world_f_core_last_psi);
			IVP_Time now_time = core.environment.get_current_time();
			IVP_Time ref_time = now_time - 20;
			core.time_of_calm_reference[0] = ref_time;

			core.sim_unit_of_core.do_sim_unit_union_find();

			return core.sim_unit_of_core.sim_unit_calc_movement_state(core.environment);
		}
		return IVP_TRUE;
	}

	public void revive_object_for_simulation()
	{
		if (this.get_movement_state() == IVP_MT_NOT_SIM)
		{

			this.friction_core.sim_unit_of_core.sim_unit_revive_for_simulation(this.friction_core.environment);
		}
	}

	protected IVP_Real_Object(IVP_Cluster cluster, IVP_SurfaceManager surface_manager_, IVP_Template_Real_Object templ_obj, in IVP_U_Quat q_world_f_object, in IVP_U_Point position)
		: base(cluster, templ_obj)
	{
		ivp_serial = get_environment().get_next_serial();
		IVP_U_Quat q_world_f_object_static = default;
		scoped ref readonly IVP_U_Quat q_world_f_object_p = ref q_world_f_object;
		if (Unsafe.IsNullRef(in q_world_f_object))
		{
			q_world_f_object_p = ref q_world_f_object_static;
			q_world_f_object_static.init();
		}

		exact_synapses = null;
		invalid_synapses = null;
		friction_synapses = null;
		surface_manager = surface_manager_;
		anchors = null;
		ov_element = null;
		flags = default;
		q_core_f_object = null;
		shift_core_f_object.set_to_zero();
		cache_object = null;
		controller_phantom = null;

		{
			System.ReadOnlySpan<byte> src = templ_obj.get_nocoll_group_ident();
			int n;
			for (n = 0; n < IVP_NO_COLL_GROUP_STRING_LEN && src[n] != 0; n++) nocoll_group_ident[n] = src[n];
			for (; n < IVP_NO_COLL_GROUP_STRING_LEN; n++) nocoll_group_ident[n] = 0;
		}
		physical_core = new IVP_Core(this, in q_world_f_object_p, in position, templ_obj.physical_unmoveable, templ_obj.enable_piling_optimization);
		this.friction_core = physical_core;
		this.original_core = physical_core;

		if (templ_obj.physical_unmoveable != IVP_FALSE)
		{
			this.set_movement_state(IVP_MT_STATIC);
		}
		else
		{
			this.set_movement_state(IVP_MT_NOT_SIM);
		}

		this.l_default_material = templ_obj.material;

		physical_core.environment.get_cluster_manager().add_object(this);

		this.client_data = templ_obj.client_data;
	}

	protected override void Destruct()
	{
		this.controller_phantom?.Delete(); this.controller_phantom = null;
		get_hull_manager().delete_hull_manager();
		clear_internal_references();

		{
			IVP_Event_Object event_deleted = new IVP_Event_Object();
			event_deleted.real_object = this;
			event_deleted.environment = environment;
			environment.fire_event_object_deleted(event_deleted);
		}

		if (this.flags.collision_listener_exists != 0)
		{
			environment.get_cluster_manager().fire_event_collision_object_deleted(this);
		}

		if (this.flags.object_listener_exists != 0)
		{
			IVP_Event_Object event_deleted = new IVP_Event_Object();
			event_deleted.real_object = this;
			event_deleted.environment = environment;
			environment.get_cluster_manager().fire_event_object_deleted(event_deleted);
		}

		physical_core.environment.get_cluster_manager().remove_object(this);

		if (cache_object != null)
		{
			IVP_Cache_Object_Manager.invalid_cache_object(this);
		}

		physical_core.unlink_obj_from_core_and_maybe_destroy(this);

		if (original_core != physical_core)
		{
			original_core.unlink_obj_from_core_and_maybe_destroy(this);
		}

		if ((friction_core != original_core) && (friction_core != physical_core))
		{
			friction_core.unlink_obj_from_core_and_maybe_destroy(this);
		}

		NativeMemory.Free(q_core_f_object); q_core_f_object = null;

		base.Destruct();
	}

	public void delete_silently()
	{
		IVP_Real_Object tmp_o = this;
		tmp_o.Delete(); tmp_o = null;
	}

	internal void recalc_invalid_mindists_of_object()
	{
		IVP_Synapse_Real first_syn, next_syn;

		for (first_syn = invalid_synapses; first_syn != null; first_syn = next_syn)
		{
			next_syn = first_syn.get_next();

			IVP_Mindist mdist = first_syn.get_mindist();

			mdist.recalc_invalid_mindist();
			if (mdist.recalc_result == IVP_MDRR_INTRUSION)
			{
				continue;
			}

			IVP_Mindist_Manager mm = environment.get_mindist_manager();
			mm.remove_invalid_mindist(mdist);
			mm.insert_exact_mindist(mdist);

			if (mdist.get_length() < 0)
			{
				continue;
			}
		}
	}

	internal void recalc_exact_mindists_of_object()
	{
		IVP_Synapse_Real first_syn, next_syn;
		IVP_Mindist_Manager mm = environment.get_mindist_manager();

		for (first_syn = exact_synapses; first_syn != null; first_syn = next_syn)
		{
			next_syn = first_syn.get_next();
			IVP_Mindist mdist = first_syn.get_mindist();
			mm.recalc_exact_mindist(mdist);
		}
	}

	internal void get_all_near_mindists()
	{
		IVP_Movement_Type temp_movement = (IVP_Movement_Type)physical_core.movement_state;

		physical_core.movement_state = IVP_MT_GET_MINDIST;
		physical_core.environment.get_mindist_manager().recheck_ov_element(this);

		this.physical_core.movement_state = temp_movement;
	}

	public void recheck_collision_filter()
	{
		if (this.ov_element != null)
		{
			physical_core.environment.get_mindist_manager().recheck_ov_element(this);
		}
	}

	internal void unlink_contact_points(IVP_BOOL silent)
	{
		IVP_Synapse_Friction fr_synapse;
		while ((fr_synapse = this.get_first_friction_synapse()) != null)
		{
			IVP_Contact_Point fr_mindist = fr_synapse.get_contact_point();
			IVP_Friction_System fr_sys = fr_mindist.l_friction_system;
			IVP_Core core0, core1;
			core0 = fr_mindist.get_synapse(0).l_obj.friction_core;
			core1 = fr_mindist.get_synapse(1).l_obj.friction_core;
			if (silent == IVP_FALSE)
			{
				core0.ensure_core_to_be_in_simulation();
				core1.ensure_core_to_be_in_simulation();
			}
			fr_sys.delete_friction_distance(fr_mindist);
			if (fr_sys.friction_dist_number == 0)
			{
				fr_sys.Delete(); fr_sys = null;
			}
		}
	}

	internal void clear_internal_references()
	{
		IVP_Anchor my_anchor;
		IVP_Anchor last_anchor = null;
		while ((my_anchor = this.get_first_anchor()) != null)
		{
			my_anchor.object_is_going_to_be_deleted_event(this);
			if (my_anchor == last_anchor)
			{
				throw ivp_fatal_error();
			}
			last_anchor = my_anchor;
		}

		unlink_contact_points(IVP_TRUE);

		IVP_Synapse_Real fr_synapse;
		while ((fr_synapse = this.get_first_exact_synapse()) != null)
		{
			IVP_Mindist my_mindist = fr_synapse.get_mindist();
			my_mindist.Delete(); my_mindist = null;
		}
	}

	public void get_m_world_f_object_AT(ref IVP_U_Matrix m_world_f_object_out)
	{
		calc_at_matrix(get_environment().get_current_time(), ref m_world_f_object_out);
	}

	public void get_quat_world_f_object_AT(ref IVP_U_Quat quat_world_f_object, ref IVP_U_Point position)
	{
		calc_at_quaternion(get_environment().get_current_time(), ref quat_world_f_object, ref position);
	}

	public void calc_at_matrix(IVP_Time current_time, ref IVP_U_Matrix m_world_f_object_out)
	{
		IVP_U_Quat q_world_f_object = default;
		IVP_Core core = get_core();
		core.inline_calc_at_quaternion(current_time, ref q_world_f_object);
		core.inline_calc_at_position(current_time, ref m_world_f_object_out.vv);
		q_world_f_object.set_matrix(ref m_world_f_object_out);

		if (flags.shift_core_f_object_is_zero == IVP_FALSE)
		{
			m_world_f_object_out.vmult4(in this.shift_core_f_object, ref m_world_f_object_out.vv);
		}

		if (this.q_core_f_object != null)
		{
			q_world_f_object.inline_set_mult_quat(in q_world_f_object, in *this.q_core_f_object);
			q_world_f_object.set_matrix(ref m_world_f_object_out);
		}
	}

	public void calc_at_quaternion(IVP_Time current_time,
		ref IVP_U_Quat q_world_f_object_out,
		ref IVP_U_Point position_out)
	{
		IVP_Core core = this.get_core();
		core.inline_calc_at_quaternion(current_time, ref q_world_f_object_out);
		core.inline_calc_at_position(current_time, ref position_out);

		if (flags.shift_core_f_object_is_zero == IVP_FALSE)
		{
			IVP_U_Matrix m_world_f_object = default;
			q_world_f_object_out.set_matrix(ref m_world_f_object);
			m_world_f_object.vv.set(in position_out);
			m_world_f_object.vmult4(in this.shift_core_f_object, ref position_out);
		}

		if (this.q_core_f_object != null)
		{
			q_world_f_object_out.inline_set_mult_quat(in q_world_f_object_out, in *this.q_core_f_object);
		}
	}

	public void init_object_core(IVP_Environment i_environment, IVP_Template_Real_Object templ)
	{
		IVP_U_Float_Point center = default;
		IVP_U_Quat mass_axis = default;
		IVP_U_Matrix m_object_f_core = default;
		mass_axis.init();

		IVP_OBJECT_TYPE type = get_type();

		if (templ.mass_center_override != null)
		{
			center.set(in templ.mass_center_override->get_position());
		}
		else
		{
			surface_manager.get_mass_center(ref center);
		}

		mass_axis.set_matrix(ref m_object_f_core);
		m_object_f_core.vv.set(in center);

		set_new_m_object_f_core(in m_object_f_core);

		IVP_Core core = get_core();

		IVP_FLOAT rad = 0.0f, rad_dev = 0.0f;
		switch (type)
		{
			case IVP_POLYGON:
				surface_manager.get_radius_and_radius_dev_to_given_center(in center, ref rad, ref rad_dev);
				break;
			case IVP_BALL:
				rad = 0.0f;
				rad_dev = 0.0f;
				break;
			default:
				throw ivp_fatal_error();
		}
		rad += this.get_extra_radius();

		core.set_radius(rad, rad_dev);

		IVP_DOUBLE mass = templ.mass;
		if (templ.mass < P_RES_EPS)
		{
			mass = 1.0f;
		}
		ref IVP_U_Float_Hesse rot_inertia = ref core.rot_inertia;

		if (templ.rot_inertia_is_factor != IVP_FALSE)
		{
			IVP_U_Float_Point rot_in = default;
			switch (type)
			{
				case IVP_POLYGON:
					surface_manager.get_rotation_inertia(ref rot_in);
					break;
				case IVP_BALL:
					{
						IVP_DOUBLE rot = (2.0f / 5.0f) * rad * rad;
						rot_in.set(rot, rot, rot);
						break;
					}
				default:
					throw ivp_fatal_error();
			}

			rot_inertia.set_pairwise_mult(in rot_in, in templ.rot_inertia);
			rot_inertia.mult(mass);
		}
		else
		{
			rot_inertia.set(in templ.rot_inertia);
		}

		if (templ.auto_check_rot_inertia != 0.0f)
		{
			IVP_FLOAT min_inertia_value = rot_inertia.real_length() * templ.auto_check_rot_inertia;
			int hh;
			for (hh = 0; hh < 3; hh++)
			{
				if (rot_inertia.k[hh] < min_inertia_value)
				{
					rot_inertia.k[hh] = min_inertia_value;
				}
			}
		}

		rot_inertia.hesse_val = mass;

		core.speed_damp_factor = (IVP_FLOAT)templ.speed_damp_factor;
		core.rot_speed_damp_factor.set(in templ.rot_speed_damp_factor);

		IVP_U_Matrix m_core_f_object = default;
		m_core_f_object.set_transpose(in m_object_f_core);

		core.rot_speed.set_to_zero();
		core.speed.set_to_zero();

		core.calc_calc();
		core.transform_PSI_matrizes_core(in m_object_f_core);
		IVP_Event_Sim es = new IVP_Event_Sim(i_environment, i_environment.get_next_PSI_time() - i_environment.get_current_time());
		core.calc_next_PSI_matrix_zero_speed(es);
	}

	public int get_collision_check_reference_count()
	{
		IVP_OV_Element ov = get_ov_element();
		if (ov == null) return -1;
		return ov.collision_fvector.len();
	}

	public void get_geom_center_world_space(ref IVP_U_Point geom_center_out)
	{
		ref readonly IVP_U_Matrix m_world_f_core = ref get_core().get_m_world_f_core_PSI();
		geom_center_out.set(in m_world_f_core.vv);
	}

	public IVP_FLOAT get_geom_radius()
	{
		return get_core().upper_limit_radius;
	}

	public IVP_RETURN_TYPE convert_phantom_to_object()
	{
		IVP_BOOL collision_was_enabled = flags.collision_detection_enabled;
		enable_collision_detection(IVP_FALSE);
		this.controller_phantom?.Delete(); this.controller_phantom = null;
		if (get_movement_state() == IVP_MT_STATIC_PHANTOM)
		{
			set_movement_state(IVP_MT_STATIC);
		}
		if (collision_was_enabled == IVP_TRUE)
		{
			enable_collision_detection(collision_was_enabled);
		}
		return IVP_OK;
	}

	public void convert_to_phantom(IVP_Template_Phantom tmpl)
	{
		this.controller_phantom?.Delete(); this.controller_phantom = null;
		controller_phantom = new IVP_Controller_Phantom(this, tmpl);
	}

	public void beam_object_to_new_position(in IVP_U_Quat rotation_world_f_object, in IVP_U_Point position_w_f_o, IVP_BOOL optimize_for_repeated_calls)
	{
		IVP_Core core = this.get_core();
		IVP_U_Quat rotation_world_f_core = rotation_world_f_object;
		IVP_U_Point position_w_f_c = position_w_f_o;

		if (flags.shift_core_f_object_is_zero == IVP_FALSE)
		{
			IVP_U_Matrix m_world_f_object = default;
			rotation_world_f_object.set_matrix(ref m_world_f_object);

			m_world_f_object.vv.set(in position_w_f_o);
			IVP_U_Float_Point inv_shift_core_f_object = default;
			inv_shift_core_f_object.set_negative(in shift_core_f_object);
			m_world_f_object.vmult4(in inv_shift_core_f_object, ref position_w_f_c);
		}

		if (this.q_core_f_object != null)
		{
			rotation_world_f_core.set_div_unit_quat(in rotation_world_f_object, in *this.q_core_f_object);
		}

		IVP_Calc_Next_PSI_Solver nps = new IVP_Calc_Next_PSI_Solver(core);
		nps.set_transformation(in rotation_world_f_core, in position_w_f_c, optimize_for_repeated_calls);
	}

	public void async_add_speed_object_ws(in IVP_U_Float_Point speed_vec)
	{
		this.ensure_in_simulation();
		this.physical_core.speed_change.add(in speed_vec);
	}

	public void async_add_rot_speed_object_cs(in IVP_U_Float_Point rotation_vec)
	{
		this.ensure_in_simulation();
		IVP_Core core = this.get_core();
		core.rot_speed_change.add(in rotation_vec);
	}

	public void async_push_object_ws(in IVP_U_Point position_ws_, in IVP_U_Float_Point impulse_ws_)
	{
		this.ensure_in_simulation();
		IVP_Core core = this.get_core();
		IVP_U_Matrix m_world_f_core = default;
		core.calc_at_matrix(get_environment().get_current_time(), ref m_world_f_core);

		IVP_U_Float_Point impulse_cs = default;
		IVP_U_Float_Point position_cs = default;
		m_world_f_core.vimult4(in position_ws_, ref position_cs);
		m_world_f_core.vimult3(in impulse_ws_, ref impulse_cs);
		core.async_push_core(in position_cs, in impulse_cs, in impulse_ws_);
	}

	public void ensure_in_simulation()
	{

		if (this.get_movement_state() != IVP_MT_NOT_SIM)
		{
			this.get_core().reset_freeze_check_values();
		}
		else
		{
			environment.add_revive_core(this.friction_core);
		}
	}
}

public partial class IVP_Object
{
	protected IVP_Object(IVP_Cluster father, IVP_Template_Object templ)
	{
		this.init(father.environment);
		father.add_object(this);
		this.name = p_strdup(templ.get_name());
	}

	protected IVP_Object(IVP_Environment env)
	{
		this.init(env);
	}

	private void init(IVP_Environment env)
	{
		next_in_cluster = prev_in_cluster = null; father_cluster = null;
		environment = env;
		name = null;
		this.set_type(IVP_NONE);
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		if (father_cluster != null)
		{
			this.father_cluster.remove_object(this);
		}
		this.name = null;
		environment = null;
	}
}

public partial class IVP_Cluster
{
	internal IVP_Cluster(IVP_Environment env) : base(env)
	{
		objects = null;
		this.set_type(IVP_CLUSTER);
	}

	protected override void Destruct()
	{
		while (objects != null)
		{
			objects.Delete();
		}
		base.Destruct();
	}

	internal void add_object(IVP_Object @object)
	{
		@object.next_in_cluster = objects;
		@object.prev_in_cluster = null;
		if (objects != null)
		{
			objects.prev_in_cluster = @object;
		}
		objects = @object;
		@object.father_cluster = this;
	}

	internal void remove_object(IVP_Object @object)
	{
		if (@object.prev_in_cluster == null)
		{
			objects = @object.next_in_cluster;
		}
		else
		{
			@object.prev_in_cluster.next_in_cluster = @object.next_in_cluster;
		}

		if (@object.next_in_cluster != null)
		{
			@object.next_in_cluster.prev_in_cluster = @object.prev_in_cluster;
		}
	}
}
