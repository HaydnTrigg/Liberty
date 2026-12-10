namespace Liberty.Physics;

public unsafe partial class IVP_SurfaceBuilder_Ledge_Soup
{
	private IVP_Compact_Surface* compact_surface;
	private int number_of_terminal_spheres;
	private int number_of_nodes;
	private IVP_DOUBLE smallest_radius;
	private IVV_Sphere_Cluster[] spheres_cluster;
	private IVP_U_Vector_Ptr<IVP_Compact_Ledge> c_ledge_vec = new IVP_U_Vector_Ptr<IVP_Compact_Ledge>();

	private IVP_U_Vector<IVV_Sphere> rec_spheres = new IVP_U_Vector<IVV_Sphere>();
	private IVP_U_Vector<IVV_Sphere> terminal_spheres = new IVP_U_Vector<IVV_Sphere>();

	private IVP_U_Float_Point extents_min;
	private IVP_U_Float_Point extents_max;

	private IVP_Template_Surbuild_LedgeSoup parameters;

	private IVP_Compact_Ledge* first_compact_ledge;
	private IVP_Compact_Poly_Point* first_poly_point;
	private int n_poly_points_allocated;

	private IVP_I_FPoint_VHash point_hash;

	private IVP_Compact_Ledgetree_Node* ledgetree_work;

	protected IVP_U_Vector<IVV_Sphere> all_spheres = new IVP_U_Vector<IVV_Sphere>();

}
