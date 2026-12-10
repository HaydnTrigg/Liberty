global using static Liberty.Physics.ivp_object_polygon_tetra;

using System.Threading;

namespace Liberty.Physics;

public static partial class ivp_object_polygon_tetra
{
	public static IVP_DOUBLE P_Pop_Eps;
	public static IVP_DOUBLE P_Pop_Scal_Eps;
	public static IVP_DOUBLE P_Pop_Too_Flat_Eps;
}

public partial class IVP_Poly_Surface
{
	public IVP_Material l_material;
	public IVP_Object_Polygon_Tetra tetras;
	public object l_p_debug_surface;
}

public class IVP_Poly_Point
{
	private static int serial_counter;

	public IVP_U_Point base_point;
	internal readonly int serial = Interlocked.Increment(ref serial_counter);

	public IVP_Poly_Point() { tmp.tetra_point = null; }
	public IVP_Object_Polygon_Tetra l_tetras;

	public struct tmp_union
	{
		public object tetra_point;
		public int compact_index;
	}
	public tmp_union tmp;
}

public partial class IVP_Tri_Edge
{
	private static int serial_counter;
	internal readonly int serial = Interlocked.Increment(ref serial_counter);

	public IVP_Poly_Point start_point;

	public IVP_Triangle triangle;
	public IVP_Tri_Edge next;
	public IVP_Tri_Edge prev;
	public IVP_Tri_Edge behind;
	public IVP_Tri_Edge opposite;

	public struct tmp_gen
	{
		public sbyte checked_in;
		public sbyte hash_class;
		public sbyte concav_flag;
		public object tetra_point;
	}
	public struct tmp_union
	{
		public tmp_gen gen;
	}
	public tmp_union tmp;

	public IVP_DOUBLE concavity;
}

public partial class IVP_Triangle : P_List_Elem<IVP_Triangle>
{
	public IVP_Triangle next;
	public IVP_Triangle prev;
	public IVP_Triangle other_side;
	public IVP_Triangle pierced_triangle;

	public struct flags_struct
	{
		public sbyte is_terminal;
		public sbyte is_hidden;
		public ushort ledge_group;
	}
	public flags_struct flags;

	public IVP_Poly_Surface ivp_surface;
	public IVP_Tri_Edge[] three_edges = new IVP_Tri_Edge[3];

	public struct ivp_triangle_tmp
	{
		public struct ivp_triangle_gen
		{
			public IVP_U_Hesse hesse;
		}
		public ivp_triangle_gen gen;
	}
	public ivp_triangle_tmp tmp;
	public int index;

	IVP_Triangle P_List_Elem<IVP_Triangle>.next { get => next; set => next = value; }
	IVP_Triangle P_List_Elem<IVP_Triangle>.prev { get => prev; set => prev = value; }
}

public class IVP_Extra_Point : IVP_Poly_Point
{
	public IVP_Extra_Point next;
}

public partial class IVP_Object_Polygon_Tetra
{
	public IVP_Template_Polygon template_polygon;
	public IVP_Hash points_to_edge_hash;

	public IVP_Real_Object real_object;

	public P_List<IVP_Triangle> triangles = new P_List<IVP_Triangle>();

	public IVP_Poly_Point[] points;
	public int n_points;

	public IVP_Poly_Surface[] surfaces;
	public int n_surfaces;

	public IVP_Extra_Point extra_points;
	public int n_extra_points;
}
