using System.Threading;

namespace Liberty.Physics;

public partial class IVP_Poly_Surface
{
}

public class IVP_Poly_Point
{
	private static int serial_counter;

	public IVP_U_Point base_point;
	internal readonly int serial = Interlocked.Increment(ref serial_counter);

	public int compact_index;
}

public partial class IVP_Tri_Edge
{
	private static int serial_counter;
	internal readonly int serial = Interlocked.Increment(ref serial_counter);

	public IVP_Poly_Point start_point;

	public IVP_Triangle triangle;
	public IVP_Tri_Edge next;
	public IVP_Tri_Edge prev;
	public IVP_Tri_Edge opposite;
}

public partial class IVP_Triangle : P_List_Elem<IVP_Triangle>
{
	public IVP_Triangle next;
	public IVP_Triangle prev;
	public IVP_Triangle other_side;
	public IVP_Triangle pierced_triangle;

	public struct flags_struct
	{
		public sbyte is_hidden;
	}
	public flags_struct flags;

	public IVP_Tri_Edge[] three_edges = new IVP_Tri_Edge[3];

	public IVP_U_Hesse hesse;
	public int index;

	IVP_Triangle P_List_Elem<IVP_Triangle>.next { get => next; set => next = value; }
	IVP_Triangle P_List_Elem<IVP_Triangle>.prev { get => prev; set => prev = value; }
}

public partial class IVP_Object_Polygon_Tetra
{
	public IVP_Template_Polygon template_polygon;
	public IVP_Hash points_to_edge_hash;

	public P_List<IVP_Triangle> triangles = new P_List<IVP_Triangle>();

	public IVP_Poly_Point[] points;
	public int n_points;


}
