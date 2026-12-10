namespace Liberty.Physics;

public unsafe partial class IVP_Compact_Ledge_Generator
{
	private IVP_point_hash point_hash;

	private IVP_U_Vector<IVP_Poly_Point> point_vec = new IVP_U_Vector<IVP_Poly_Point>();
	private IVP_U_Vector_Ptr<IVP_Compact_Triangle> triangle_vec = new IVP_U_Vector_Ptr<IVP_Compact_Triangle>();
	private int point_cnt;
	private int edge_cnt;
	private int n_triangles;
	private IVP_Hash edge_hash;

	private IVP_Compact_Ledge* compact_ledge;
	private IVP_U_Vector<IVP_Triangle> orig_triangles;
}
