using System.Collections.Generic;

namespace Liberty.Physics;

public partial class IVP_Compact_Ledge_Generator
{
	private IVP_point_hash point_hash;

	private IVP_U_Vector<IVP_Poly_Point> point_vec = new IVP_U_Vector<IVP_Poly_Point>();
	private int point_cnt;
	private int n_triangles;
	private Dictionary<IVP_Tri_Edge, IVP_Compact_Edge> edge_hash;

	private IVP_U_Vector<IVP_Triangle> orig_triangles;
}
