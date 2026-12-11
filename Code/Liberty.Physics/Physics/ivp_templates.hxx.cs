using System;

namespace Liberty.Physics;

public partial class IVP_Template_Object
{
}

public partial class IVP_Template_Real_Object : IVP_Template_Object
{
	internal string nocoll_group_ident = "";

	public bool physical_unmoveable;
	public IVP_Material material;

	public string get_nocoll_group_ident() { return nocoll_group_ident; }

	public IVP_DOUBLE mass;

	public bool rot_inertia_is_factor;
	public IVP_U_Float_Point rot_inertia;
	public IVP_FLOAT auto_check_rot_inertia;

	public IVP_DOUBLE speed_damp_factor;
	public IVP_U_Point rot_speed_damp_factor;
	public IVP_FLOAT extra_radius;

	public IVP_U_Matrix? mass_center_override;

	public object? client_data;
}

public partial class IVP_Template_Ball
{
	public IVP_FLOAT radius;
}
