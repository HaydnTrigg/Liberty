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
	IVP_ES_PSI_HULL,
	IVP_ES_PSI_SHORT,
	IVP_ES_PSI_CRITIC,
	IVP_ES_AT,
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
	internal IVP_Real_Object static_object;
	internal IVP_Controller_Manager controller_manager;
	internal IVP_Cache_Object_Manager cache_object_manager;
	internal IVP_Material_Manager l_material_manager;

	internal IVP_U_Memory short_term_mem;
	internal IVP_U_Memory sim_unit_mem;

	internal IVP_DOUBLE delta_PSI_time;
	internal IVP_DOUBLE inv_delta_PSI_time;
	internal IVP_U_Point gravity;
	internal IVP_FLOAT gravity_scalar;

	internal IVP_U_Vector<IVP_Listener_Collision> collision_listeners = new IVP_U_Vector<IVP_Listener_Collision>();
	internal IVP_U_Vector<IVP_Core> core_revive_list = new IVP_U_Vector<IVP_Core>();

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
	public IVP_U_Memory get_memory_manager() { return short_term_mem; }
	public IVP_U_Memory get_sim_unit_mem() { return sim_unit_mem; }

	public IVP_Range_Manager get_range_manager() { return range_manager; }
	public IVP_Material_Manager get_material_manager() { return l_material_manager; }
	public IVP_Collision_Filter get_collision_filter() { return collision_filter; }
	public IVP_Anomaly_Manager get_anomaly_manager() { return anomaly_manager; }
	public IVP_Anomaly_Limits get_anomaly_limits() { return anomaly_limits; }

	public IVP_Time get_current_time() { return current_time; }

	public ref readonly IVP_U_Point get_gravity() { return ref gravity; }

	public int environment_magic_number;
}

public partial class IVP_Application_Environment
{
	public int n_cache_object;

	public IVP_Collision_Filter collision_filter;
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
	public IVP_U_Vector<IVP_Environment> environments = new IVP_U_Vector<IVP_Environment>();
}
