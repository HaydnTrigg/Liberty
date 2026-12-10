
using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public partial class IVP_Freeze_Manager
{
	public IVP_Freeze_Manager()
	{
		init_freeze_manager();
	}

	public void init_freeze_manager()
	{
		freeze_check_dtime = 0.3f;
	}
}

public unsafe partial class IVP_Environment
{
	internal IVP_Environment(IVP_Environment_Manager manager, IVP_Application_Environment appl_env, string company_name, uint auth_code)
	{
		standard_gravity_controller = null;
		time_manager = null;
		sim_units_manager = null;
		cluster_manager = null;
		mindist_manager = null;
		ov_tree_manager = null;
		collision_filter = null;
		range_manager = null;
		anomaly_manager = null;
		anomaly_limits = null;
		performancecounter = null;
		universe_manager = null;
		static_object = null;
		statistic_manager = new IVP_Statistic_Manager();
		freeze_manager.freeze_check_dtime = 0.0f;
		better_statisticsmanager = null;
		controller_manager = null;
		cache_object_manager = null;
		l_active_value_manager = null;
		l_material_manager = null;
		short_term_mem = null;
		sim_unit_mem = null;
		time_since_last_blocking = 0.0f;
		delta_PSI_time = 0.0f;
		inv_delta_PSI_time = 0.0f;
		gravity = default;
		gravity_scalar = 0.0f;
		collision_listeners = new IVP_U_Vector<IVP_Listener_Collision>();
		psi_listeners = new IVP_U_Vector<IVP_Listener_PSI>();
		core_revive_list = new IVP_U_Vector<IVP_Core>();
		constraint_listeners = new IVP_U_Vector<IVP_Listener_Constraint>();
		environment_manager = null;
		current_time = default;
		next_serial = 0;
		time_of_next_psi = default;
		time_of_last_psi = default;
		current_time_code = 0;
		mindist_event_timestamp_reference = 0;
		next_movement_check = 0;
		state = 0;
		integrated_energy_damp = 0.0f;
		global_object_listeners = new IVP_U_Vector<IVP_Listener_Object>();
		collision_delegator_roots = new IVP_U_Vector<IVP_Collision_Delegator_Root>();
		debug_information = null;
		delete_debug_information = 0;
		draw_vectors = null;
		client_data = 0;
		environment_magic_number = 0;

		get_freeze_manager().init_freeze_manager();

		state = IVP_ES_AT;
		statistic_manager.l_environment = this;

		{
			l_material_manager = appl_env.material_manager;
			if (l_material_manager == null)
			{
				l_material_manager = new IVP_Material_Manager(IVP_TRUE);
			}

			l_active_value_manager = appl_env.env_active_float_manager;
			if (l_active_value_manager == null)
			{
				l_active_value_manager = new IVP_U_Active_Value_Manager(IVP_TRUE);
			}

			collision_filter = appl_env.collision_filter;
			if (collision_filter == null)
			{
				collision_filter = new IVP_Collision_Filter_Coll_Group_Ident(IVP_TRUE);
			}

			anomaly_manager = appl_env.anomaly_manager;
			if (anomaly_manager == null)
			{
				anomaly_manager = new IVP_Anomaly_Manager(IVP_TRUE);
			}

			anomaly_limits = appl_env.anomaly_limits;
			if (anomaly_limits == null)
			{
				anomaly_limits = new IVP_Anomaly_Limits(IVP_TRUE);
			}

			if (appl_env.default_collision_delegator_root == null)
			{
				collision_delegator_roots.add(new IVP_Collision_Delegator_Root_Mindist());
			}
			else
			{
				collision_delegator_roots.add(appl_env.default_collision_delegator_root);
			}

			universe_manager = appl_env.universe_manager;
		}

		{
			standard_gravity_controller = new IVP_Standard_Gravity_Controller();
			IVP_U_Point temp_grav = new IVP_U_Point(0.0f, 9.83f, 0.0f);
			set_gravity(ref temp_grav);
			standard_gravity_controller.grav_vec.set(in temp_grav);
			manager.environments.add(this);
		}

		controller_manager = new IVP_Controller_Manager(this);

		set_delta_PSI_time(1.0f / 66.0f);
		cluster_manager = new IVP_Cluster_Manager(this);
		sim_units_manager = new IVP_Sim_Units_Manager(this);
		time_manager = new IVP_Time_Manager();
		mindist_manager = new IVP_Mindist_Manager(this);
		ov_tree_manager = new IVP_OV_Tree_Manager();
		this.better_statisticsmanager = new IVP_BetterStatisticsmanager();

		this.range_manager = appl_env.range_manager;
		if (appl_env.range_manager == null)
		{
			this.range_manager = new IVP_Range_Manager(this, IVP_TRUE);
		}

		if (appl_env.performancecounter != null)
		{
			this.performancecounter = appl_env.performancecounter;
		}
		else
		{
			this.performancecounter = new IVP_PerformanceCounter_Simple();
		}
		cache_object_manager = new IVP_Cache_Object_Manager(appl_env.n_cache_object);

		environment_manager = manager;
		current_time_code = 1;
		current_time = 0.0f;
		time_of_next_psi = get_delta_PSI_time();

		{
			short_term_mem = new IVP_U_Memory();
			sim_unit_mem = new IVP_U_Memory();

			int ssizeh = appl_env.scratchpad_size >> 1;
			short_term_mem.init_mem_transaction_usage((byte*)appl_env.scratchpad_addr, ssizeh);
			sim_unit_mem.init_mem_transaction_usage(ssizeh + (byte*)appl_env.scratchpad_addr, ssizeh);
		}

		next_movement_check = IVP_MOVEMENT_CHECK_COUNT;

		integrated_energy_damp = IVP_Inline_Math.ivp_expf((IVP_FLOAT)(log(0.9f)) * get_delta_PSI_time());

		IVP_Mindist_Minimize_Solver.init_mms_function_table();
		IVP_Mindist_Event_Solver.init_mim_function_table();

		{
			IVP_Template_Ball b = new IVP_Template_Ball();
			b.radius = 1.0f;
			IVP_Template_Real_Object t = new IVP_Template_Real_Object();
			t.set_name("static_object");
			t.physical_unmoveable = IVP_TRUE;
			IVP_U_Matrix mco = default;
			mco.init();
			mco.vv.set_to_zero();
			t.mass_center_override = &mco;

			IVP_U_Point position = default; position.set_to_zero();
			this.static_object = this.create_ball(b, t, in Unsafe.NullRef<IVP_U_Quat>(), in position);
		}

		environment_magic_number = IVP_Environment_Magic_Number;
	}

	public void set_delta_PSI_time(IVP_DOUBLE psi_time)
	{
		delta_PSI_time = psi_time;
		inv_delta_PSI_time = 1.0f / delta_PSI_time;
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{

		if (environment_magic_number != IVP_Environment_Magic_Number)
		{
			return;
		}

		{
			for (int i = psi_listeners.len() - 1; i >= 0; i--)
			{
				IVP_Listener_PSI lis = psi_listeners.element_at(i);
				lis.environment_will_be_deleted(this);
			}
		}

		static_object.delete_silently();
		static_object = null;
		cluster_manager.Delete(); cluster_manager = null;

		standard_gravity_controller = null;
		controller_manager = null;
		time_manager.Delete(); time_manager = null;
		sim_units_manager = null;
		mindist_manager.Delete(); mindist_manager = null;
		ov_tree_manager = null;
		this.better_statisticsmanager = null;

		performancecounter.environment_is_going_to_be_deleted(this);

		collision_filter.environment_will_be_deleted(this);
		collision_filter = null;

		anomaly_manager.environment_will_be_deleted(this);
		anomaly_manager = null;

		anomaly_limits.environment_will_be_deleted(this);
		anomaly_limits = null;

		l_active_value_manager.environment_will_be_deleted(this);
		l_active_value_manager = null;

		l_material_manager.environment_will_be_deleted(this);
		l_material_manager = null;

		range_manager.environment_will_be_deleted(this);
		range_manager = null;

		for (int k = collision_delegator_roots.len() - 1; k >= 0; k--)
		{
			IVP_Collision_Delegator_Root cdr = collision_delegator_roots.element_at(k);
			cdr.environment_is_going_to_be_deleted_event(this);
		}
		collision_delegator_roots.clear();

		short_term_mem.Delete(); short_term_mem = null;
		sim_unit_mem.Delete(); sim_unit_mem = null;
		cache_object_manager.Delete(); cache_object_manager = null;

		environment_manager.environments.remove(this);
		this.delete_draw_vector_debug();
	}

	public void fire_object_is_removed_from_collision_detection(IVP_Real_Object obj)
	{
		for (int k = collision_delegator_roots.len() - 1; k >= 0; k--)
		{
			IVP_Collision_Delegator_Root cdr = collision_delegator_roots.element_at(k);
			cdr.object_is_removed_from_collision_detection(obj);
		}
	}

	public void set_gravity(ref IVP_U_Point gravity_)
	{
		this.gravity.set(in gravity_);
		this.gravity_scalar = gravity_.real_length();
		this.standard_gravity_controller.set_standard_gravity(ref gravity_);
	}

	public IVP_Cluster get_root_cluster()
	{
		return this.cluster_manager.get_root_cluster();
	}

	public void simulate_variable_time_step(IVP_FLOAT delta_time)
	{
		this.get_betterstatisticsmanager().set_simulation_time(get_current_time().get_time() + delta_time);
		time_manager.simulate_variable_time_step(this, delta_time);
	}

	internal void set_current_time(IVP_Time time)
	{
		current_time_code++;
		current_time = time;
	}

	public void delete_draw_vector_debug()
	{
		IVP_Draw_Vector_Debug dv, next_dv;

		dv = this.draw_vectors;
		while (dv != null)
		{
			if (dv.debug_text != null) dv.debug_text = null;
			next_dv = dv.next;
			dv = next_dv;
		}
		this.draw_vectors = null;
	}

	public IVP_Polygon create_polygon(IVP_SurfaceManager vic, IVP_Template_Real_Object templ, in IVP_U_Quat rotation, in IVP_U_Point position)
	{
		return new IVP_Polygon(get_root_cluster(), vic, templ, in rotation, in position);
	}

	public IVP_Ball create_ball(IVP_Template_Ball templ_ball, IVP_Template_Real_Object templ, in IVP_U_Quat rotation, in IVP_U_Point position)
	{
		return new IVP_Ball(get_root_cluster(), templ_ball, templ, in rotation, in position);
	}

	public void add_listener_object_global(IVP_Listener_Object listener)
	{
		this.global_object_listeners.add(listener);
	}

	public void fire_event_object_created(IVP_Event_Object obj_event)
	{
		int i;
		for (i = this.global_object_listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Object lis = this.global_object_listeners.element_at(i);
			lis.event_object_created(obj_event);
		}
	}

	public void fire_event_object_deleted(IVP_Event_Object obj_event)
	{
		int i;
		for (i = this.global_object_listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Object lis = this.global_object_listeners.element_at(i);
			lis.event_object_deleted(obj_event);
		}
	}

	public void fire_event_object_frozen(IVP_Event_Object obj_event)
	{
		int i;
		for (i = this.global_object_listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Object lis = this.global_object_listeners.element_at(i);
			lis.event_object_frozen(obj_event);
		}
	}

	public void fire_event_object_revived(IVP_Event_Object obj_event)
	{
		int i;
		for (i = this.global_object_listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Object lis = this.global_object_listeners.element_at(i);
			lis.event_object_revived(obj_event);
		}
	}

	internal void fire_event_post_collision(IVP_Event_Collision coll)
	{
		int i;
		for (i = collision_listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Collision lis = collision_listeners.element_at(i);
			if ((lis.get_enabled_callbacks() & (int)IVP_LISTENER_COLLISION_CALLBACK_POST_COLLISION) == 0)
				continue;
			lis.event_post_collision(coll);
		}
	}

	internal void fire_event_friction_created(IVP_Event_Friction coll)
	{
		int i;
		for (i = collision_listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Collision lis = collision_listeners.element_at(i);
			if ((lis.get_enabled_callbacks() & (int)IVP_LISTENER_COLLISION_CALLBACK_FRICTION) == 0)
				continue;
			lis.event_friction_created(coll);
		}
	}

	internal void fire_event_friction_deleted(IVP_Event_Friction coll)
	{
		int i;
		for (i = collision_listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Collision lis = collision_listeners.element_at(i);
			if ((lis.get_enabled_callbacks() & (int)IVP_LISTENER_COLLISION_CALLBACK_FRICTION) == 0)
				continue;
			lis.event_friction_deleted(coll);
		}
	}

	internal void fire_event_PSI()
	{
		int i;
		IVP_Event_PSI @event = new IVP_Event_PSI();
		@event.environment = this;
		for (i = psi_listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_PSI lis = psi_listeners.element_at(i);
			lis.event_PSI(@event);
		}
	}

	public void add_listener_collision_global(IVP_Listener_Collision listener)
	{
		collision_listeners.add(listener);
	}

	internal void simulate_psi(IVP_Time psi_time)
	{

		state = IVP_ES_PSI;
		if (core_revive_list.len() != 0)
		{
			revive_cores_PSI();
		}

		IVP_Universe_Manager um = this.get_universe_manager();
		if (um != null)
		{
			IVP_Cluster_Manager cm = get_cluster_manager();
			cm.check_for_unused_objects(um);
		}

		l_active_value_manager.refresh_psi_active_values(this);
		fire_event_PSI();

		get_mindist_manager().recalc_all_exact_wheel_mindist();

		IVP_Vector_of_Cores_128 touched_cores = new IVP_Vector_of_Cores_128();
		get_sim_units_manager().simulate_sim_units_psi(this, touched_cores);

		IVP_Vector_of_Hulls_128 active_hulls = new IVP_Vector_of_Hulls_128();
		IVP_Calc_Next_PSI_Solver.commit_all_calc_next_PSI_matrix(this, touched_cores, active_hulls);

		state = IVP_ES_PSI_HULL;
		IVP_Calc_Next_PSI_Solver.commit_all_hull_managers(this, active_hulls);

		state = IVP_ES_PSI_SHORT;
		get_mindist_manager().recalc_all_exact_mindists();

		state = IVP_ES_PSI_CRITIC;
		get_mindist_manager().recalc_all_exact_mindists_events();

		this.state = IVP_ES_AT;
		return;
	}
}

public partial class IVP_Environment_Manager
{
	private IVP_Environment_Manager()
	{
		environments.elems = null;
		ivp_willamette_optimization = 0;
	}

	public IVP_Environment create_environment(IVP_Application_Environment appl_env, string costumer_name, uint auth_code)
	{
		IVP_Environment new_en = new IVP_Environment(this, appl_env, costumer_name, auth_code);
		return new_en;
	}

	private static readonly IVP_Environment_Manager static_environment_manager = new IVP_Environment_Manager();

	public static IVP_Environment_Manager get_environment_manager()
	{

		return (static_environment_manager);
	}
}
