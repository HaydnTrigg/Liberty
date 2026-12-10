global using static Liberty.Physics.IVP_SURBUILD_LEDGE_SOUP_MERGE_POINT_TYPES;

namespace Liberty.Physics;

public enum IVP_SURBUILD_LEDGE_SOUP_MERGE_POINT_TYPES
{
	IVP_SLMP_NO_MERGE,
	IVP_SLMP_MERGE_AND_REALLOCATE,
	IVP_SLMP_MERGE_NO_REALLOCATE,
}

public partial class IVP_Template_Surbuild_LedgeSoup
{
	public IVP_BOOL build_root_convex_hull;

	public IVP_BOOL free_input_compact_ledges;

	public IVP_BOOL link_to_input_compact_ledges;

	public IVP_SURBUILD_LEDGE_SOUP_MERGE_POINT_TYPES merge_points;

	public IVP_Template_Surbuild_LedgeSoup()
	{
		build_root_convex_hull = IVP_FALSE;
		link_to_input_compact_ledges = IVP_FALSE;
		free_input_compact_ledges = IVP_TRUE;
		merge_points = IVP_SLMP_MERGE_AND_REALLOCATE;
	}
}
