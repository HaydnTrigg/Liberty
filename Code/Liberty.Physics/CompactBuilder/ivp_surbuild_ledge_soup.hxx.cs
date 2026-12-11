namespace Liberty.Physics;

public partial class IVP_SurfaceBuilder_Ledge_Soup
{
	private IVP_Compact_Surface compact_surface;
	private int number_of_terminal_spheres;
	private IVP_DOUBLE smallest_radius;
	private IVV_Sphere_Cluster[] spheres_cluster;
	private IVP_U_Vector<IVP_Compact_Ledge> c_ledge_vec = new IVP_U_Vector<IVP_Compact_Ledge>();

	private IVP_U_Vector<IVV_Sphere> terminal_spheres = new IVP_U_Vector<IVV_Sphere>();

	private IVP_U_Float_Point extents_min;
	private IVP_U_Float_Point extents_max;

	protected IVP_U_Vector<IVV_Sphere> all_spheres = new IVP_U_Vector<IVV_Sphere>();

}
