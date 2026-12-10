global using static Liberty.Physics.ivp_environment;
global using static Liberty.Physics.IVP_ENV_STATE;

namespace Liberty.Physics;

public static partial class ivp_environment
{
	public const int IVP_Environment_Magic_Number = 123456;
	public const int IVP_MOVEMENT_CHECK_COUNT = 10;
}

public enum IVP_ENV_STATE
{
	IVP_ES_PSI,
	IVP_ES_PSI_INTEGRATOR,
	IVP_ES_PSI_HULL,
	IVP_ES_PSI_SHORT,
	IVP_ES_PSI_CRITIC,
	IVP_ES_AT,
}

public partial class IVP_Statistic_Manager
{
	public IVP_Environment l_environment;
	public IVP_Time last_statistic_output;

	public IVP_FLOAT max_rescue_speed;
	public IVP_FLOAT max_speed_gain;
	public int impact_sys_num;
	public int impact_counter;
	public int impact_sum_sys;
	public int impact_hard_rescue_counter;
	public int impact_rescue_after_counter;
	public int impact_delayed_counter;
	public int impact_coll_checks;
	public int impact_unmov;
	public IVP_DOUBLE sum_energy_destr;

	public int sum_of_mindists;
	public int mindists_generated;
	public int mindists_deleted;
	public int range_intra_exceeded;
	public int range_world_exceeded;

	public int processed_fmindists;
	public int global_fmd_counter;
}

public partial class IVP_Freeze_Manager
{
	public IVP_FLOAT freeze_check_dtime;
}

public interface IVP_Listener_Constraint
{
}

public partial class IVP_Environment
{
	internal IVP_Standard_Gravity_Controller standard_gravity_controller;
	internal IVP_Time_Manager time_manager;
	internal IVP_Sim_Units_Manager sim_units_manager;
	internal IVP_Cluster_Manager cluster_manager;
	internal IVP_Mindist_Manager mindist_manager;
	internal IVP_OV_Tree_Manager ov_tree_manager;
	internal IVP_Collision_Filter collision_filter;
	internal IVP_Range_Manager range_manager;
	internal IVP_Anomaly_Manager anomaly_manager;
	internal IVP_Anomaly_Limits anomaly_limits;
	internal IVP_PerformanceCounter performancecounter;
	internal IVP_Universe_Manager universe_manager;
	internal IVP_Real_Object static_object;
	internal IVP_Statistic_Manager statistic_manager = new IVP_Statistic_Manager();
	internal IVP_Freeze_Manager freeze_manager = new IVP_Freeze_Manager();
	internal IVP_BetterStatisticsmanager better_statisticsmanager;
	internal IVP_Controller_Manager controller_manager;
	internal IVP_Cache_Object_Manager cache_object_manager;
	internal IVP_U_Active_Value_Manager l_active_value_manager;
	internal IVP_Material_Manager l_material_manager;

	internal IVP_U_Memory short_term_mem;
	internal IVP_U_Memory sim_unit_mem;

	internal IVP_DOUBLE time_since_last_blocking;
	internal IVP_DOUBLE delta_PSI_time;
	internal IVP_DOUBLE inv_delta_PSI_time;
	internal IVP_U_Point gravity;
	internal IVP_FLOAT gravity_scalar;

	internal IVP_U_Vector<IVP_Listener_Collision> collision_listeners = new IVP_U_Vector<IVP_Listener_Collision>();
	internal IVP_U_Vector<IVP_Listener_PSI> psi_listeners = new IVP_U_Vector<IVP_Listener_PSI>();
	internal IVP_U_Vector<IVP_Core> core_revive_list = new IVP_U_Vector<IVP_Core>();
	internal IVP_U_Vector<IVP_Listener_Constraint> constraint_listeners = new IVP_U_Vector<IVP_Listener_Constraint>();

	internal IVP_Environment_Manager environment_manager;

	internal IVP_BOOL must_perform_movement_check()
	{
		next_movement_check--;
		if (next_movement_check == 0)
		{
			next_movement_check = (short)(IVP_MOVEMENT_CHECK_COUNT * 3 / 2 + (short)ToInt(ivp_rand() * (IVP_MOVEMENT_CHECK_COUNT / 2)));
			return IVP_TRUE;
		}
		else
		{
			return IVP_FALSE;
		}
	}

	internal IVP_Time current_time;
	internal int next_serial;
	internal int get_next_serial() { return next_serial++; }
	internal IVP_Time time_of_next_psi;
	internal IVP_Time time_of_last_psi;
	internal IVP_Time_CODE current_time_code;
	internal IVP_Time_CODE mindist_event_timestamp_reference;
	internal short next_movement_check;
	internal IVP_ENV_STATE state;

	internal IVP_DOUBLE integrated_energy_damp;
	internal IVP_DOUBLE get_integrated_energy_damp() { return integrated_energy_damp; }

	public IVP_U_Vector<IVP_Listener_Object> global_object_listeners = new IVP_U_Vector<IVP_Listener_Object>();
	public IVP_U_Vector<IVP_Collision_Delegator_Root> collision_delegator_roots = new IVP_U_Vector<IVP_Collision_Delegator_Root>();

	public IVP_Debug_Manager debug_information;
	public IVP_BOOL delete_debug_information;
	public IVP_Draw_Vector_Debug draw_vectors;

	public IVP_Time get_next_PSI_time() { return time_of_next_psi; }
	public IVP_Time get_old_time_of_last_PSI() { return time_of_last_psi; }
	public IVP_FLOAT get_delta_PSI_time() { return delta_PSI_time; }
	public IVP_FLOAT get_inv_delta_PSI_time() { return inv_delta_PSI_time; }
	public IVP_Time_CODE get_current_time_code() { return current_time_code; }
	public IVP_ENV_STATE get_env_state() { return state; }

	public IVP_Time_Manager get_time_manager() { return time_manager; }
	public IVP_Controller_Manager get_controller_manager() { return controller_manager; }
	public IVP_Mindist_Manager get_mindist_manager() { return mindist_manager; }
	public IVP_Sim_Units_Manager get_sim_units_manager() { return sim_units_manager; }
	public IVP_Cache_Object_Manager get_cache_object_manager() { return cache_object_manager; }
	public IVP_OV_Tree_Manager get_ov_tree_manager() { return ov_tree_manager; }
	public IVP_Cluster_Manager get_cluster_manager() { return cluster_manager; }
	public IVP_Debug_Manager get_debug_manager() { return debug_information; }
	public IVP_U_Memory get_memory_manager() { return short_term_mem; }
	public IVP_PerformanceCounter get_performancecounter() { return performancecounter; }
	public IVP_U_Memory get_sim_unit_mem() { return sim_unit_mem; }
	public IVP_U_Memory get_short_term_mem() { return short_term_mem; }

	public IVP_Range_Manager get_range_manager() { return range_manager; }
	public IVP_Material_Manager get_material_manager() { return l_material_manager; }
	public IVP_Collision_Filter get_collision_filter() { return collision_filter; }
	public IVP_Statistic_Manager get_statistic_manager() { return statistic_manager; }
	public IVP_BetterStatisticsmanager get_betterstatisticsmanager() { return better_statisticsmanager; }
	public IVP_U_Active_Value_Manager get_active_value_manager() { return l_active_value_manager; }
	public IVP_Universe_Manager get_universe_manager() { return universe_manager; }
	public IVP_Anomaly_Manager get_anomaly_manager() { return anomaly_manager; }
	public IVP_Anomaly_Limits get_anomaly_limits() { return anomaly_limits; }
	public IVP_Real_Object get_static_object() { return static_object; }
	public IVP_Freeze_Manager get_freeze_manager() { return freeze_manager; }

	public IVP_Time get_current_time() { return current_time; }

	public ref readonly IVP_U_Point get_gravity() { return ref gravity; }
	public IVP_Standard_Gravity_Controller get_gravity_controller() { return standard_gravity_controller; }

	public nint client_data;

	public int environment_magic_number;
}

public partial class IVP_Application_Environment
{
	public int n_cache_object;
	public nint scratchpad_addr;
	public int scratchpad_size;

	public IVP_Material_Manager material_manager;
	public IVP_Collision_Filter collision_filter;
	public IVP_Universe_Manager universe_manager;
	public IVP_PerformanceCounter performancecounter;
	public IVP_Anomaly_Manager anomaly_manager;
	public IVP_Anomaly_Limits anomaly_limits;
	public IVP_Collision_Delegator_Root default_collision_delegator_root;
	public IVP_U_Active_Value_Manager env_active_float_manager;
	public IVP_Range_Manager range_manager;
}

public partial class IVP_Vector_of_Hulls_128 : IVP_U_Vector<IVP_Hull_Manager_Base>
{
	public IVP_Vector_of_Hulls_128() : base(128, true) { }
}

public partial class IVP_Vector_of_Cores_128 : IVP_U_Vector<IVP_Core>
{
	public IVP_Vector_of_Cores_128() : base(128, true) { }
}

public partial class IVP_Environment_Manager
{
	public int ivp_willamette_optimization;
	public IVP_U_Vector<IVP_Environment> environments = new IVP_U_Vector<IVP_Environment>();
}
