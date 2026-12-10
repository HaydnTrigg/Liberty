using System;
using System.Runtime.InteropServices;

namespace Liberty.Physics;

public partial class IVP_Template_Object
{
	internal string name;

	public string get_name() { return name; }
}

public partial class IVP_Template_Cluster : IVP_Template_Object
{
}

public unsafe partial class IVP_Template_Real_Object : IVP_Template_Object
{
	internal IVP_Array8<byte> nocoll_group_ident;

	public IVP_BOOL physical_unmoveable;
	public IVP_BOOL enable_piling_optimization;
	public IVP_BOOL pinned;
	public IVP_Material material;

	public ReadOnlySpan<byte> get_nocoll_group_ident() { return MemoryMarshal.CreateReadOnlySpan(ref nocoll_group_ident[0], IVP_NO_COLL_GROUP_STRING_LEN); }

	public IVP_DOUBLE mass;

	public IVP_BOOL rot_inertia_is_factor;
	public IVP_U_Float_Point rot_inertia;
	public IVP_FLOAT auto_check_rot_inertia;

	public IVP_DOUBLE speed_damp_factor;
	public IVP_U_Point rot_speed_damp_factor;
	public IVP_FLOAT extra_radius;

	public IVP_U_Matrix* mass_center_override;

	public object? client_data;
}

public partial class IVP_Template_Ball
{
	public IVP_FLOAT radius;
}
