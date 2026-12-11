global using static Liberty.Physics.ivp_compact_surface;

namespace Liberty.Physics;

public static class ivp_compact_surface
{
	public const float IVP_COMPACT_SURFACE_DEVIATION_STEP_SIZE = (1.0f / 250.0f);
}

public sealed class IVP_Compact_Surface
{
	public IVP_U_Float_Point3 mass_center;
	public IVP_U_Float_Point3 rotation_inertia;
	public IVP_FLOAT upper_limit_radius;
	public uint max_factor_surface_deviation;
	private IVP_Compact_Ledgetree_Node ledgetree_root;

	internal void set_compact_ledge_tree_root(IVP_Compact_Ledgetree_Node root) { ledgetree_root = root; }

	public IVP_Compact_Ledgetree_Node get_compact_ledge_tree_root()
	{
		return ledgetree_root;
	}
}
