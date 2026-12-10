global using static Liberty.Physics.ivp_real_object;
global using static Liberty.Physics.IVP_Movement_Type;

using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public static partial class ivp_real_object
{
	public const int IVP_NO_COLL_GROUP_STRING_LEN = 8;

	public static bool IVP_MTIS_SIMULATED(IVP_Movement_Type var) => var < IVP_MT_NOT_SIM;
	public static int IVP_MTIS_CAN_COLLIDE(IVP_Movement_Type var) => (int)var & 0x07;
	public static int IVP_MTIS_IS_MOVING(IVP_Movement_Type var) => (int)var & 0x07;
	public static int IVP_MTIS_IS_STATIC(IVP_Movement_Type var) => (int)var & 0x10;
}

public enum IVP_Movement_Type
{
	IVP_MT_UNDEFINED = 0,
	IVP_MT_MOVING = 0x01,
	IVP_MT_SLOW = 0x02,
	IVP_MT_CALM = 0x03,
	IVP_MT_NOT_SIM = 0x08,
	IVP_MT_STATIC_PHANTOM = 0x09,
	IVP_MT_STATIC = 0x10,
	IVP_MT_GET_MINDIST = 0x21,
}

public partial class IVP_Hull_Manager_Base_Gradient
{
	public IVP_Time last_vpsi_time;
	public IVP_FLOAT gradient;
	public IVP_FLOAT center_gradient;
	public IVP_FLOAT hull_value_last_vpsi;
	public IVP_FLOAT hull_center_value_last_vpsi;
	public IVP_FLOAT hull_value_next_psi;
	public int time_of_next_reset;

	public IVP_Hull_Manager_Base_Gradient() { last_vpsi_time = new IVP_Time(0.0f); }
}

public partial class IVP_Hull_Manager_Base : IVP_Hull_Manager_Base_Gradient
{
	internal IVP_U_Min_List sorted_synapses;
}

public unsafe partial class IVP_Real_Object_Fast_Static : IVP_Object
{
	internal IVP_Controller_Phantom controller_phantom;
	internal IVP_Synapse_Real exact_synapses;
	internal IVP_Synapse_Real invalid_synapses;
	internal IVP_Synapse_Friction friction_synapses;
	internal IVP_U_Quat* q_core_f_object;
	internal IVP_U_Float_Point shift_core_f_object;

	protected IVP_Real_Object_Fast_Static(IVP_Cluster father, IVP_Template_Object templ) : base(father, templ) { }

	public ref readonly IVP_U_Float_Point get_shift_core_f_object() { return ref shift_core_f_object; }
}

public struct IVP_Real_Object_Fast_Flags
{
	public IVP_Movement_Type object_movement_state;
	public IVP_BOOL collision_detection_enabled;
	public IVP_BOOL shift_core_f_object_is_zero;
	public uint object_listener_exists;
	public uint collision_listener_exists;
	public uint collision_listener_listens_to_friction;
}

public partial class IVP_Real_Object_Fast : IVP_Real_Object_Fast_Static
{
	internal IVP_Cache_Object cache_object;
	internal IVP_Hull_Manager_Base hull_manager;

	public IVP_Real_Object_Fast_Flags flags;

	public IVP_Real_Object_Fast(IVP_Cluster father, IVP_Template_Object templ) : base(father, templ)
	{
		hull_manager = new IVP_Hull_Manager();
	}
}

public unsafe partial class IVP_Real_Object : IVP_Real_Object_Fast, IVP_Serial
{
	internal IVP_Anchor anchors;

	internal IVP_SurfaceManager surface_manager;

	public int ivp_serial;
	int IVP_Serial.ivp_serial => ivp_serial;

	public IVP_Array8<byte> nocoll_group_ident;
	public IVP_Material l_default_material;
	public IVP_OV_Element ov_element;
	public IVP_FLOAT extra_radius;

	public IVP_Core physical_core;
	public IVP_Core friction_core;
	public IVP_Core original_core;

	public IVP_Anchor get_first_anchor() { return anchors; }

	public IVP_Synapse_Real get_first_exact_synapse() { return exact_synapses; }
	public IVP_Synapse_Friction get_first_friction_synapse() { return friction_synapses; }
	public IVP_Hull_Manager get_hull_manager() { return (IVP_Hull_Manager)this.hull_manager; }

	public IVP_SurfaceManager get_surface_manager() { return surface_manager; }
	public IVP_OV_Element get_ov_element() { return ov_element; }

	public void set_movement_state(IVP_Movement_Type mt) { flags.object_movement_state = mt; }
	public IVP_FLOAT get_extra_radius() { return extra_radius; }

	public IVP_Real_Object to_nonconst() { return this; }

	public object? client_data;

	public IVP_Core get_core() { return physical_core; }
	public IVP_Core get_original_core() { return original_core; }
	public IVP_Movement_Type get_movement_state() { return (IVP_Movement_Type)flags.object_movement_state; }

	public IVP_BOOL is_collision_detection_enabled()
	{
		return (IVP_BOOL)flags.collision_detection_enabled;
	}

	public IVP_Controller_Phantom get_controller_phantom() { return controller_phantom; }
}
