global using static Liberty.Physics.ivp_friction;
global using static Liberty.Physics.IVP_CONTACT_POINT_BREAK_STATUS;

namespace Liberty.Physics;

public static partial class ivp_friction
{
	public const int IVP_SLOWLY_TURN_ON_KEEPER = 20;

	public const int IVP_MAX_FRICTION_MATRIX = 150;
	public const float IVP_MAX_ADHESION_GAUSS = 0.01f;

	public const float IVP_MINIMAL_REAL_FRICTION_LEN = 0.005f;
	public const float MAX_ENERGY_DESTROY = 0.1f;
	public const int IVP_EASE_EVERY_NTH_PSI = 5;
}

public partial class IVP_Impact_Solver_Long_Term : IVP_Contact_Situation
{
	public short index_in_fs;
	public short impacts_while_system;
	public IVP_BOOL coll_time_is_valid;
	public IVP_BOOL friction_is_broken;

	public struct impact_data
	{
		public IVP_FLOAT rescue_speed_addon;
		public IVP_FLOAT distance_reached_in_time;
		public IVP_FLOAT percent_energy_conservation;
	}
	public impact_data impact;

	public struct friction_data
	{
		public IVP_Array2<IVP_Friction_Info_For_Core> friction_infos;
		public int has_negative_pull_since;
		public IVP_FLOAT dist_len;
	}
	public friction_data friction;

	public IVP_FLOAT virtual_mass;
	public IVP_FLOAT inv_virtual_mass;

	public IVP_Array2<IVP_Core> contact_core;

	public IVP_Array2<IVP_U_Float_Point> span_friction_v;

	public IVP_Array2<IVP_U_Float_Point> contact_point_cs;
	public IVP_Array2<IVP_U_Float_Point> contact_cross_nomal_cs;

	public void init_tmp_contact_info() { impacts_while_system = 0; coll_time_is_valid = IVP_FALSE; friction_is_broken = IVP_FALSE; }

	public IVP_Impact_Solver_Long_Term() { init_tmp_contact_info(); }

	public IVP_DOUBLE get_closing_speed()
	{
		IVP_DOUBLE result = 0.0f;
		IVP_Core c0;
		if ((c0 = this.contact_core[0]) != null)
		{
			result = (c0.speed.dot_product(in this.surf_normal) +
				c0.rot_speed.dot_product(in this.contact_cross_nomal_cs[0]));
		}

		IVP_Core c1;
		if ((c1 = this.contact_core[1]) != null)
		{
			result -= c1.speed.dot_product(in this.surf_normal) +
				c1.rot_speed.dot_product(in this.contact_cross_nomal_cs[1]);
		}
		return result;
	}
}

public unsafe partial class IVP_Synapse_Friction
{
	public IVP_Synapse_Friction next, prev;
	public IVP_Real_Object l_obj;

	protected IVP_Contact_Point contact_point;
	protected short status;

	public IVP_Compact_Edge* edge;

	public IVP_Real_Object get_object() { return l_obj; }
	public IVP_Synapse_Friction get_next() { return next; }
	public IVP_Synapse_Friction get_prev() { return prev; }
	public IVP_Contact_Point get_contact_point() { return contact_point; }
	public void set_contact_point(IVP_Contact_Point cp) { contact_point = cp; }

	public IVP_SYNAPSE_POLYGON_STATUS get_status() { return (IVP_SYNAPSE_POLYGON_STATUS)status; }
}

public partial class IVP_Contact_Point_Fast_Static
{
	internal IVP_Contact_Point next_dist_in_friction;
	internal IVP_Contact_Point prev_dist_in_friction;

	internal IVP_Array2<IVP_Synapse_Friction> synapse;

	internal IVP_FLOAT inv_virt_mass_mindist_no_dir;

	internal IVP_BOOL two_friction_values;

	protected IVP_Contact_Point_Fast_Static()
	{
		synapse[0] = new IVP_Synapse_Friction();
		synapse[1] = new IVP_Synapse_Friction();
	}
}

public enum IVP_CONTACT_POINT_BREAK_STATUS
{
	IVP_CPBS_NORMAL,
	IVP_CPBS_NEEDS_RECHECK,
	IVP_CPBS_BROKEN,
}

public partial class IVP_Contact_Point_Fast : IVP_Contact_Point_Fast_Static
{
	internal IVP_Array2<IVP_FLOAT> span_friction_s;

	internal IVP_Impact_Solver_Long_Term tmp_contact_info;

	internal IVP_FLOAT real_friction_factor;

	internal IVP_FLOAT integrated_destroyed_energy;
	internal IVP_FLOAT inv_triangle_det;
	internal IVP_FLOAT old_energy_dynamic_fr;
	internal IVP_FLOAT now_friction_pressure;
	internal IVP_FLOAT last_gap_len;

	internal IVP_FLOAT get_gap_length() { return last_gap_len; }

	internal short slowly_turn_on_keeper;
	internal IVP_CONTACT_POINT_BREAK_STATUS cp_status;
	internal int has_negative_pull_since;
	internal IVP_Time last_time_of_recalc_friction_s_vals;
}

public partial class IVP_Contact_Point : IVP_Contact_Point_Fast
{
	internal IVP_Friction_System l_friction_system;

	internal IVP_Impact_Solver_Long_Term get_lt() { return tmp_contact_info; }

	public IVP_Synapse_Friction get_synapse(int i) { return synapse[i]; }
}

public partial class IVP_Friction_Core_Pair
{
	internal IVP_U_Vector<IVP_Contact_Point> fr_dists = new IVP_U_Vector<IVP_Contact_Point>();

	internal IVP_U_Float_Point span_vector_sum;

	public int next_ease_nr_psi;
	public IVP_Time last_impact_time_pair;
	public IVP_FLOAT integrated_anti_energy;
	public IVP_Array2<IVP_Core> objs;
}

public partial class IVP_Friction_Sys_Energy : IVP_Controller_Independent
{
	public IVP_Friction_System l_friction_system;

	public virtual IVP_CONTROLLER_PRIORITY get_controller_priority() { return IVP_CP_ENERGY_FRICTION; }

	public IVP_DOUBLE get_mimumum_simulation_frequency() { return 1.0f; }
}

public partial class IVP_Friction_Sys_Static : IVP_Controller_Independent
{
	public IVP_Friction_System l_friction_system;

	public virtual IVP_CONTROLLER_PRIORITY get_controller_priority() { return IVP_CP_STATIC_FRICTION; }

	public virtual IVP_DOUBLE get_minimum_simulation_frequency() { return 1.0f; }
}

public partial class IVP_Friction_Info_For_Core
{
	public IVP_U_Vector<IVP_Contact_Point> friction_springs = new IVP_U_Vector<IVP_Contact_Point>();
	public IVP_Friction_System l_friction_system;
}

public partial class IVP_Friction_System : IVP_Controller_Dependent
{
	internal IVP_Environment l_environment;

	internal IVP_Friction_Sys_Static static_fs_handle = new IVP_Friction_Sys_Static();
	internal IVP_Friction_Sys_Energy energy_fs_handle = new IVP_Friction_Sys_Energy();

	internal IVP_Friction_System next_friction_system;
	internal IVP_Friction_System prev_friction_system;
	internal IVP_Contact_Point first_friction_dist;

	public IVP_U_Vector<IVP_Core> cores_of_friction_system = new IVP_U_Vector<IVP_Core>();
	public IVP_U_Vector<IVP_Core> moveable_cores_of_friction_system = new IVP_U_Vector<IVP_Core>();
	public IVP_U_Vector<IVP_Friction_Core_Pair> fr_pairs_of_objs = new IVP_U_Vector<IVP_Friction_Core_Pair>();

	internal short friction_obj_number;
	internal short friction_dist_number;
	internal short complex_not_necessary_number;

	public IVP_BOOL union_find_necessary;
	public IVP_BOOL fr_sys_simulated;

	public int get_fr_dist_number() { return friction_dist_number; }
	public IVP_Contact_Point get_first_friction_dist() { return first_friction_dist; }
	public IVP_Contact_Point get_next_friction_dist(IVP_Contact_Point old) { return old.next_dist_in_friction; }
	public IVP_Contact_Point get_prev_friction_dist(IVP_Contact_Point old) { return old.prev_dist_in_friction; }

	public virtual IVP_CONTROLLER_PRIORITY get_controller_priority() { return IVP_CP_DYNAMIC_FRICTION; }

	public IVP_DOUBLE sum_energy_destroyed;
	public static int friction_global_counter;
}

public partial class IVP_Mutual_Energizer
{
	private IVP_U_Float_Point trans_vec_world;
	private IVP_Array2<IVP_U_Float_Point> rot_vec_obj;
	private IVP_DOUBLE trans_speed_potential;
	private IVP_Array2<IVP_DOUBLE> trans_inertia;
	private IVP_Array2<IVP_DOUBLE> inv_trans_inertia;
	private IVP_DOUBLE rot_speed_potential;
	private IVP_Array2<IVP_DOUBLE> rot_inertia;
	private IVP_Array2<IVP_DOUBLE> inv_rot_inertia;

	private IVP_DOUBLE rot_energy_potential;
	private IVP_DOUBLE trans_energy_potential;

	public IVP_Array2<IVP_Core> core;
	public IVP_DOUBLE whole_mutual_energy;
}

public partial class IVP_Friction_Manager
{
}
