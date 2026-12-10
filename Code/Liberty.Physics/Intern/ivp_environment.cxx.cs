
using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public unsafe partial class IVP_Environment
{
	internal IVP_Environment(IVP_Environment_Manager manager, IVP_Application_Environment appl_env)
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
		static_object = null;
		controller_manager = null;
		cache_object_manager = null;
		l_material_manager = null;
		short_term_mem = null;
		sim_unit_mem = null;
		delta_PSI_time = 0.0f;
		inv_delta_PSI_time = 0.0f;
		gravity = default;
		gravity_scalar = 0.0f;
		collision_listeners = new IVP_U_Vector<IVP_Listener_Collision>();
		core_revive_list = new IVP_U_Vector<IVP_Core>();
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
		environment_magic_number = 0;

		state = IVP_ES_AT;

		{
			l_material_manager = new IVP_Material_Manager();

			collision_filter = appl_env.collision_filter;
			if (collision_filter == null)
			{
				collision_filter = new IVP_Collision_Filter_Coll_Group_Ident();
			}

			anomaly_manager = new IVP_Anomaly_Manager();
			anomaly_limits = new IVP_Anomaly_Limits();
			collision_delegator_roots.add(new IVP_Collision_Delegator_Root_Mindist());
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
		sim_units_manager = new IVP_Sim_Units_Manager();
		time_manager = new IVP_Time_Manager();
		mindist_manager = new IVP_Mindist_Manager(this);
		ov_tree_manager = new IVP_OV_Tree_Manager();

		this.range_manager = new IVP_Range_Manager(this);

		cache_object_manager = new IVP_Cache_Object_Manager(appl_env.n_cache_object);

		environment_manager = manager;
		current_time_code = 1;
		current_time = 0.0f;
		time_of_next_psi = get_delta_PSI_time();

		{
			short_term_mem = new IVP_U_Memory();
			sim_unit_mem = new IVP_U_Memory();
			short_term_mem.init_mem_transaction_usage();
			sim_unit_mem.init_mem_transaction_usage();
		}

		next_movement_check = IVP_MOVEMENT_CHECK_COUNT;

		integrated_energy_damp = IVP_Inline_Math.ivp_expf((IVP_FLOAT)(log(0.9f)) * get_delta_PSI_time());

		IVP_Mindist_Minimize_Solver.init_mms_function_table();
		IVP_Mindist_Event_Solver.init_mim_function_table();

		{
			IVP_Template_Ball b = new IVP_Template_Ball();
			b.radius = 1.0f;
			IVP_Template_Real_Object t = new IVP_Template_Real_Object();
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

		static_object.delete_silently();
		static_object = null;
		cluster_manager.Delete(); cluster_manager = null;

		standard_gravity_controller = null;
		controller_manager = null;
		time_manager.Delete(); time_manager = null;
		sim_units_manager = null;
		mindist_manager.Delete(); mindist_manager = null;
		ov_tree_manager = null;

		collision_filter.environment_will_be_deleted();
		collision_filter = null;

		anomaly_manager.environment_will_be_deleted();
		anomaly_manager = null;

		anomaly_limits.environment_will_be_deleted();
		anomaly_limits = null;

		l_material_manager.environment_will_be_deleted();
		l_material_manager = null;

		range_manager.environment_will_be_deleted();
		range_manager = null;

		for (int k = collision_delegator_roots.len() - 1; k >= 0; k--)
		{
			IVP_Collision_Delegator_Root cdr = collision_delegator_roots.element_at(k);
			cdr.environment_is_going_to_be_deleted_event();
		}
		collision_delegator_roots.clear();

		short_term_mem.Delete(); short_term_mem = null;
		sim_unit_mem.Delete(); sim_unit_mem = null;
		cache_object_manager.Delete(); cache_object_manager = null;

		environment_manager.environments.remove(this);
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
		time_manager.simulate_variable_time_step(this, delta_time);
	}

	internal void set_current_time(IVP_Time time)
	{
		current_time_code++;
		current_time = time;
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
			lis.event_post_collision(coll);
		}
	}

	public void add_listener_collision_global(IVP_Listener_Collision listener)
	{
		collision_listeners.add(listener);
	}

	internal void simulate_psi()
	{

		state = IVP_ES_PSI;
		if (core_revive_list.len() != 0)
		{
			revive_cores_PSI();
		}


		IVP_Vector_of_Cores_128 touched_cores = new IVP_Vector_of_Cores_128();
		get_sim_units_manager().simulate_sim_units_psi(this, touched_cores);

		IVP_Vector_of_Hulls_128 active_hulls = new IVP_Vector_of_Hulls_128();
		IVP_Calc_Next_PSI_Solver.commit_all_calc_next_PSI_matrix(this, touched_cores, active_hulls);

		state = IVP_ES_PSI_HULL;
		IVP_Calc_Next_PSI_Solver.commit_all_hull_managers(active_hulls);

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
	}

	public IVP_Environment create_environment(IVP_Application_Environment appl_env)
	{
		IVP_Environment new_en = new IVP_Environment(this, appl_env);
		return new_en;
	}

	private static readonly IVP_Environment_Manager static_environment_manager = new IVP_Environment_Manager();

	public static IVP_Environment_Manager get_environment_manager()
	{

		return (static_environment_manager);
	}
}
