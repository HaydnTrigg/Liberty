global using static Liberty.Physics.ivp_core;

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public static partial class ivp_core
{
	public const IVP_DOUBLE MAX_OBJECT_ROT_SPEED = IVP_PI * 0.5f;
	public const float IVP_OBJECT_MOVING_FAST = 1.0f;
}

public partial class IVP_Old_Sync_Rot_Z
{
	public IVP_U_Float_Point old_sync_rot_speed;
	public IVP_U_Quat old_sync_q_world_f_core_next_psi;
	public IVP_BOOL was_pushed_during_i_s;
}

public struct IVP_Core_Friction_Info
{
	public object union_value;

	public struct For_Unmoveables
	{
		private object union_value;
		public IVP_Friction_Hash l_friction_info_hash { readonly get => union_value as IVP_Friction_Hash; set => union_value = value; }
	}

	public struct For_Moveables
	{
		private object union_value;
		public IVP_Friction_Info_For_Core moveable_core_friction_info { readonly get => union_value as IVP_Friction_Info_For_Core; set => union_value = value; }
	}

	[UnscopedRef] public ref For_Unmoveables for_unmoveables => ref Unsafe.As<IVP_Core_Friction_Info, For_Unmoveables>(ref this);
	[UnscopedRef] public ref For_Moveables for_moveables => ref Unsafe.As<IVP_Core_Friction_Info, For_Moveables>(ref this);
}

public partial class IVP_Vector_of_Objects : IVP_U_Vector<IVP_Real_Object>
{
	private readonly IVP_Real_Object[] elem_buffer;

	public IVP_Vector_of_Objects() : base(1, true) { elem_buffer = elems; }

	public void reset() { elems = elem_buffer; memsize = 1; elems_preallocated = true; }
}

public unsafe partial class IVP_Core_Fast_Static
{
	public IVP_BOOL fast_piling_allowed_flag;
	public IVP_BOOL physical_unmoveable;
	public IVP_BOOL is_in_wakeup_vec;
	public IVP_BOOL rot_inertias_are_equal;
	public IVP_BOOL pinned;
	public IVP_FLOAT upper_limit_radius;
	public IVP_FLOAT max_surface_deviation;
	public IVP_Environment environment;
	public object car_wheel;

	internal IVP_U_Float_Hesse rot_inertia;

	public IVP_U_Float_Point rot_speed_damp_factor;

	internal IVP_U_Float_Hesse inv_rot_inertia;

	public IVP_FLOAT speed_damp_factor;
	public IVP_FLOAT inv_object_diameter;
	public IVP_U_Float_Point* spin_clipping;

	public IVP_Vector_of_Objects objects = new IVP_Vector_of_Objects();

	public IVP_Core_Friction_Info core_friction_info;

	public ref readonly IVP_U_Point_4 get_inv_masses() { return ref inv_rot_inertia; }
	public IVP_FLOAT get_mass() { return rot_inertia.hesse_val; }
	public ref readonly IVP_U_Float_Point get_rot_inertia() { return ref rot_inertia; }
	public ref readonly IVP_U_Float_Point get_inv_rot_inertia() { return ref inv_rot_inertia; }
	public IVP_FLOAT get_inv_mass() { return inv_rot_inertia.hesse_val; }
}

public partial class IVP_Core_Fast_PSI : IVP_Core_Fast_Static
{
	public IVP_Movement_Type movement_state;
	public IVP_BOOL temporarily_unmovable;
	public short impacts_since_last_PSI;
	public IVP_Time time_of_last_psi;

	public IVP_FLOAT i_delta_time;

	public IVP_U_Float_Point rot_speed_change;
	public IVP_U_Float_Point speed_change;
	public IVP_U_Float_Point rot_speed;
	public IVP_U_Float_Point speed;

	public IVP_U_Point pos_world_f_core_last_psi;
	public IVP_U_Float_Point delta_world_f_core_psis;
	public IVP_U_Quat q_world_f_core_last_psi;
	public IVP_U_Quat q_world_f_core_next_psi;
	public IVP_U_Matrix m_world_f_core_last_psi;
}

public partial class IVP_Core_Fast : IVP_Core_Fast_PSI
{
	public IVP_U_Float_Point rotation_axis_world_space;
	public IVP_FLOAT current_speed;
	public IVP_FLOAT abs_omega;
	public IVP_FLOAT max_surface_rot_speed;
}

public partial class IVP_Core : IVP_Core_Fast, IVP_Serial
{
	public int ivp_serial;
	int IVP_Serial.ivp_serial => ivp_serial;

	public IVP_U_Vector<IVP_Controller> controllers_of_core = new IVP_U_Vector<IVP_Controller>();
	public IVP_Core merged_core_which_replace_this_core;
	public IVP_Simulation_Unit sim_unit_of_core;

	public IVP_Array2<IVP_Time> time_of_calm_reference;
	public IVP_Array2<IVP_U_Float_Quat> q_world_f_core_calm_reference;
	public IVP_Array2<IVP_U_Float_Point> position_world_f_core_calm_reference;

	public struct Tmp
	{
		public IVP_Core union_find_father;
	}
	public Tmp tmp;

	public struct Tmp_Null
	{
		public IVP_Old_Sync_Rot_Z old_sync_info;
	}
	public Tmp_Null tmp_null;

	public IVP_Time_CODE mindist_event_already_done;

	public void set_fast_piling_allowed(IVP_BOOL bool_flag) { fast_piling_allowed_flag = bool_flag; }
	public IVP_BOOL fast_piling_allowed() { return (IVP_BOOL)fast_piling_allowed_flag; }

	public void calc_next_PSI_matrix(IVP_U_Vector<IVP_Core> cores_which_needs_calc_next_psi, IVP_Event_Sim e)
	{
		cores_which_needs_calc_next_psi.add(this);
	}

	public void ensure_core_in_simulation_delayed() { environment.add_revive_core(this); }

	public IVP_Environment get_environment() { return this.environment; }

	public ref readonly IVP_U_Matrix get_m_world_f_core_PSI() { return ref m_world_f_core_last_psi; }
	public ref readonly IVP_U_Point get_position_PSI() { return ref m_world_f_core_last_psi.get_position(); }
}
