namespace Liberty.Physics;

public partial class IVP_Impact_System
{
	private IVP_Environment l_environment;
	private int sum_of_pushes;
	private IVP_U_Vector<IVP_Core> i_s_pushed_cores = new IVP_U_Vector<IVP_Core>();
	private IVP_U_Vector<IVP_Core> i_s_known_cores = new IVP_U_Vector<IVP_Core>();
	private IVP_U_Vector<IVP_Friction_Core_Pair> i_s_pairs = new IVP_U_Vector<IVP_Friction_Core_Pair>();
	private IVP_Friction_System associated_fs_system;

	private void add_known_core_to_impact_system(IVP_Core new_core)
	{
		i_s_known_cores.add(new_core);
	}

	private void add_pushed_core_to_impact_system(IVP_Core new_core)
	{
		i_s_pushed_cores.add(new_core);
		new_core.tmp_null.old_sync_info.was_pushed_during_i_s = IVP_TRUE;
	}

	private IVP_BOOL core_was_already_pushed_in_system(IVP_Core test_core)
	{
		return test_core.tmp_null.old_sync_info.was_pushed_during_i_s;
	}

	private IVP_BOOL core_is_already_known_to_system(IVP_Core test_core)
	{
		object p = test_core.tmp_null.old_sync_info;
		return ivp_bool(p != null);
	}

	public static int sum_sys_impacts;
}

public ref partial struct IVP_Impact_Solver
{
	internal IVP_FLOAT rescue_speed_impact_solver;
	internal IVP_Array2<IVP_DOUBLE> virt_mass;
	internal IVP_BOOL delaying_is_allowed;
	internal int impact_reversed;
	internal int turnaround_next_time;
	internal IVP_DOUBLE energy_deformation;
	internal ref IVP_U_Matrix m_world_f_core_0;
	internal ref IVP_U_Matrix m_world_f_core_1;
	internal IVP_Array2<IVP_U_Float_Point> rot_speed;
	internal IVP_Array2<IVP_U_Float_Point> trans_speed;
	internal IVP_Array2<IVP_U_Float_Point> rot_speed_change;
	internal IVP_Array2<IVP_U_Float_Point> trans_speed_change;
	internal IVP_U_Float_Point relative_world_speed;
	internal IVP_U_Float_Point world_push_direction;
	internal IVP_U_Float_Point integral_pushes_world;

	internal ref IVP_U_Matrix m_world_f_core(int i) { if (i == 0) return ref m_world_f_core_0; return ref m_world_f_core_1; }

	public IVP_BOOL two_friction_values;
	public IVP_FLOAT sin_second_friction;
	public IVP_U_Float_Point world_direction_second_friction;

	public IVP_Array2<IVP_Core> core;
	public ref IVP_U_Float_Point obj_point_0;
	public ref IVP_U_Float_Point obj_point_1;
	public IVP_FLOAT percent_energy_conservation;
	public IVP_FLOAT cos_friction;
	public IVP_FLOAT sin_friction;
	public ref IVP_U_Float_Point surf_normal;
	public ref IVP_U_Float_Point speed;

	public ref IVP_U_Float_Point obj_point(int i) { if (i == 0) return ref obj_point_0; return ref obj_point_1; }
}
