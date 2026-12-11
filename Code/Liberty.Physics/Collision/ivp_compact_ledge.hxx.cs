global using static Liberty.Physics.ivp_compact_ledge;

using System;

namespace Liberty.Physics;

public static class ivp_compact_ledge
{
	public const float IVP_COMPACT_BOUNDINGBOX_STEP_SIZE = (1.0f / 250.0f);
	public const int IVP_CLT_N_DIRECTIONS = 3;
}

public partial struct IVP_U_Float_Point
{

	public readonly uint get_client_data()
	{
		return BitConverter.SingleToUInt32Bits(hesse_val);
	}
}

public sealed class IVP_Compact_Edge
{
	private readonly IVP_Compact_Triangle triangle;
	private readonly int edge_index;

	private int start_point_index;
	private IVP_Compact_Edge opposite;
	private bool is_virtual;

	internal IVP_Compact_Edge(IVP_Compact_Triangle triangle, int edge_index)
	{
		this.triangle = triangle;
		this.edge_index = edge_index;
	}

	public void set_start_point_index(int val) { start_point_index = val & 0xffff; }
	internal void set_opposite(IVP_Compact_Edge val) { opposite = val; }
	internal void set_is_virtual(bool val) { is_virtual = val; }

	public int get_start_point_index() { return start_point_index; }
	public bool get_is_virtual() { return is_virtual; }

	public ref IVP_Compact_Poly_Point get_start_point(IVP_Compact_Ledge c_ledge)
	{
		return ref c_ledge.get_point(this.get_start_point_index());
	}

	public IVP_Compact_Triangle get_triangle()
	{
		return triangle;
	}

	public int get_edge_index()
	{
		return edge_index;
	}

	public IVP_Compact_Edge get_opposite()
	{
		return opposite;
	}

	public IVP_Compact_Edge get_next()
	{
		return triangle.get_edge(edge_index == 2 ? 0 : edge_index + 1);
	}

	public IVP_Compact_Edge get_prev()
	{
		return triangle.get_edge(edge_index == 0 ? 2 : edge_index - 1);
	}

	public IVP_Compact_Ledge get_compact_ledge()
	{
		return triangle.get_compact_ledge();
	}
}

public sealed class IVP_Compact_Triangle
{
	private readonly IVP_Compact_Ledge ledge;

	private readonly int tri_index;
	private int pierce_index;
	private int material_index;
	private bool is_virtual;

	private readonly IVP_Compact_Edge[] c_three_edges = new IVP_Compact_Edge[3];

	internal IVP_Compact_Triangle(IVP_Compact_Ledge ledge, int tri_index)
	{
		this.ledge = ledge;
		this.tri_index = tri_index & 0xfff;
		for (int i = 0; i < 3; i++)
		{
			c_three_edges[i] = new IVP_Compact_Edge(this, i);
		}
	}

	public void set_pierce_index(int val) { pierce_index = val & 0xfff; }
	public void set_material_index(int val) { material_index = val & 0x7f; }
	internal void set_is_virtual(bool val) { is_virtual = val; }

	public int get_tri_index() { return tri_index; }
	public int get_pierce_index() { return pierce_index; }
	public int get_material_index() { return material_index; }
	public bool get_is_virtual() { return is_virtual; }

	public IVP_Compact_Edge get_first_edge() { return c_three_edges[0]; }

	public IVP_Compact_Edge get_edge(int index) { return c_three_edges[index]; }

	public IVP_Compact_Ledge get_compact_ledge()
	{
		return ledge;
	}

	public IVP_Compact_Triangle get_next_tri() { return ledge.get_triangle(tri_index + 1); }
}

public sealed class IVP_Compact_Ledge
{
	private readonly IVP_Compact_Poly_Point[] points;
	private readonly int first_point;

	private readonly IVP_Compact_Triangle[] triangles;
	private readonly int n_triangles;

	private int client_data;
	private IVP_Compact_Ledgetree_Node ledgetree_node;
	internal bool has_chilren_flag;

	internal IVP_Compact_Ledge(int n_triangles, IVP_Compact_Poly_Point[] points, int first_point)
		: this(n_triangles, n_triangles, points, first_point)
	{
	}

	internal IVP_Compact_Ledge(int n_triangles, int n_triangles_allocated, IVP_Compact_Poly_Point[] points, int first_point)
	{
		this.points = points;
		this.first_point = first_point;
		this.n_triangles = n_triangles;
		triangles = new IVP_Compact_Triangle[n_triangles_allocated];
		for (int i = 0; i < n_triangles_allocated; i++)
		{
			triangles[i] = new IVP_Compact_Triangle(this, i);
		}
	}

	public ref IVP_Compact_Poly_Point get_point(int index) { return ref points[first_point + index]; }

	internal int get_n_points() { return points.Length - first_point; }

	public IVP_Compact_Triangle get_first_triangle() { return triangles[0]; }

	public IVP_Compact_Triangle get_triangle(int index) { return index < triangles.Length ? triangles[index] : null; }

	public bool is_terminal() { return !has_chilren_flag; }

	public IVP_Compact_Ledgetree_Node get_ledgetree_node() { return ledgetree_node; }

	internal void set_ledgetree_node(IVP_Compact_Ledgetree_Node node, int node_offset)
	{
		ledgetree_node = node;
		client_data = node_offset;
	}

	internal void set_client_data(int val) { client_data = val; }

	public int get_n_triangles() { return n_triangles; }

	public int get_client_data() { return client_data; }

	internal IVP_Compact_Ledge clone()
	{
		IVP_Compact_Ledge copy = new IVP_Compact_Ledge(n_triangles, triangles.Length, points.AsSpan(first_point).ToArray(), 0);
		copy.client_data = client_data;
		copy.ledgetree_node = ledgetree_node;
		copy.has_chilren_flag = has_chilren_flag;
		for (int t = 0; t < triangles.Length; t++)
		{
			IVP_Compact_Triangle tri = triangles[t];
			IVP_Compact_Triangle copy_tri = copy.triangles[t];
			copy_tri.set_pierce_index(tri.get_pierce_index());
			copy_tri.set_material_index(tri.get_material_index());
			copy_tri.set_is_virtual(tri.get_is_virtual());
			for (int e = 0; e < 3; e++)
			{
				IVP_Compact_Edge edge = tri.get_edge(e);
				IVP_Compact_Edge copy_edge = copy_tri.get_edge(e);
				copy_edge.set_start_point_index(edge.get_start_point_index());
				copy_edge.set_is_virtual(edge.get_is_virtual());
				IVP_Compact_Edge opposite = edge.get_opposite();
				copy_edge.set_opposite(opposite != null ? copy.triangles[opposite.get_triangle().get_tri_index()].get_edge(opposite.get_edge_index()) : null);
			}
		}
		return copy;
	}
}

public sealed class IVP_Compact_Ledgetree_Node
{
	private IVP_Compact_Ledgetree_Node left;
	private IVP_Compact_Ledgetree_Node right;
	private IVP_Compact_Ledge compact_ledge;
	public IVP_U_Float_Point3 center;
	public IVP_FLOAT radius;
	public IVP_Array3<byte> box_sizes;

	internal void set_sons(IVP_Compact_Ledgetree_Node left_son, IVP_Compact_Ledgetree_Node right_son)
	{
		left = left_son;
		right = right_son;
	}

	internal void set_compact_ledge(IVP_Compact_Ledge ledge) { compact_ledge = ledge; }

	public IVP_Compact_Ledge get_compact_ledge()
	{
		return compact_ledge;
	}

	public IVP_Compact_Ledgetree_Node left_son()
	{
		return left;
	}

	public IVP_Compact_Ledgetree_Node right_son()
	{
		return right;
	}

	public bool is_terminal()
	{
		if (right == null) return true;
		else return false;
	}

	public IVP_Compact_Ledge get_compact_hull()
	{
		return compact_ledge;
	}
}
