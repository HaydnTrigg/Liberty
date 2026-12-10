namespace Liberty.Physics;

public unsafe partial class IVP_SurfaceBuilder_Polygon_Convex
{
	protected IVP_Object_Polygon_Tetra tetras;
	protected IVP_Compact_Ledge* c_ledge;
	protected IVP_point_hash poly_point_hash;

	public IVP_Compact_Ledge* get_and_remove_compact_ledge()
	{
		IVP_Compact_Ledge* ret;
		ret = c_ledge;
		c_ledge = null;
		return ret;
	}
}
