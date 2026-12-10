using System;
using System.Runtime.InteropServices;

using static Liberty.Physics.ivp_compact_recursive_cxx;

namespace Liberty.Physics;

internal static class ivp_compact_recursive_cxx
{
	public struct Triangle_Key
	{
		public IVP_Array3<int> point_index;
		public void set_tri(int a, int b, int c)
		{
			if (b < a) { int x = a; a = b; b = x; };
			if (c < a) { int x = a; a = c; c = x; };
			if (c < b) { int x = b; b = c; c = x; };
			point_index[0] = a; point_index[1] = b; point_index[2] = c;
		}
	}

	public struct Edge_Key
	{
		public IVP_Array2<int> point_index;
		public void set_edge(int a, int b)
		{
			if (b < a) { int x = a; a = b; b = x; };
			point_index[0] = a; point_index[1] = b;
		}
	}
}

public unsafe partial class IVP_Compact_Recursive
{
	public IVP_Compact_Recursive()
	{
		ledges = new IVP_U_Vector_Ptr<IVP_Compact_Ledge>(128);
	}

	public void add_compact_ledge(IVP_Compact_Ledge* ledge)
	{
		ledges.add(ledge);
	}

	private void build_convex_hull()
	{
		IVP_Hash point_hash = new IVP_Hash(1024, sizeof(IVP_U_Float_Point), 0);
		IVP_U_Vector_Ptr<IVP_U_Point> points = new IVP_U_Vector_Ptr<IVP_U_Point>();

		for (int k = ledges.len() - 1; k >= 0; k--)
		{
			IVP_Compact_Ledge* ledge = ledges.element_at(k);
			IVP_U_Float_Point* point_array = ledge->get_point_array();
			IVP_Compact_Triangle* tri = ledge->get_first_triangle();
			for (int t = ledge->get_n_triangles() - 1; t >= 0; t--)
			{
				for (int e = 0; e < 3; e++)
				{
					IVP_Compact_Edge* edge = tri->get_edge(e);
					IVP_U_Float_Point* p = &point_array[edge->get_start_point_index()];
					if (point_hash.find(new ReadOnlySpan<byte>(p, sizeof(IVP_U_Float_Point))) != 0) continue;
					point_hash.add(new ReadOnlySpan<byte>(p, sizeof(IVP_U_Float_Point)), (nint)p);
					IVP_U_Point* new_point = (IVP_U_Point*)p_malloc((uint)sizeof(IVP_U_Point));
					*new_point = default;
					new_point->set(in *p);
					new_point->hesse_val = p->hesse_val;
					points.add(new_point);
				}
				tri = tri->get_next_tri();
			}
		}

		hull = IVP_SurfaceBuilder_Pointsoup.convert_pointsoup_to_compact_ledge(points);

		for (int x = points.len() - 1; x >= 0; x--)
		{
			p_free(points.element_at(x));
		}
	}

	private void set_rekursive_convex_hull()
	{
		IVP_Hash point_hash = new IVP_Hash(1024, sizeof(IVP_U_Float_Point), -1);
		int n_points_in_hash = 0;

		Triangle_Key triangle_key = default;

		Edge_Key edge_key = default;

		IVP_Hash triangle_hash = new IVP_Hash(1024, sizeof(Triangle_Key), 0);
		IVP_Hash edge_hash = new IVP_Hash(1024, sizeof(Edge_Key), 0);

		IVP_U_Float_Point** p = stackalloc IVP_U_Float_Point*[3];
		Span<int> pi = stackalloc int[3];

		for (int ledge_i = ledges.len() - 1; ledge_i >= 0; ledge_i--)
		{
			IVP_Compact_Ledge* ledge = ledges.element_at(ledge_i);

			IVP_Compact_Triangle* tri = ledge->get_first_triangle();

			for (int t = ledge->get_n_triangles() - 1; t >= 0; tri = tri->get_next_tri(), t--)
			{
				p[0] = tri->get_edge(0)->get_start_point(ledge);
				p[1] = tri->get_edge(1)->get_start_point(ledge);
				p[2] = tri->get_edge(2)->get_start_point(ledge);
				for (int i = 0; i < 3; i++)
				{
					int ind = (int)point_hash.find(new ReadOnlySpan<byte>(p[i], sizeof(IVP_U_Float_Point)));
					if (ind < 0)
					{
						point_hash.add(new ReadOnlySpan<byte>(p[i], sizeof(IVP_U_Float_Point)), n_points_in_hash);
						ind = n_points_in_hash++;
					}
					pi[i] = ind;
				}
				triangle_key.set_tri(pi[0], pi[1], pi[2]);
				if (triangle_hash.find(MemoryMarshal.AsBytes(new ReadOnlySpan<Triangle_Key>(in triangle_key))) == 0)
				{
					triangle_hash.add(MemoryMarshal.AsBytes(new ReadOnlySpan<Triangle_Key>(in triangle_key)), (nint)tri);
				}

				for (int j = 0; j < 3; j++)
				{
					edge_key.set_edge(pi[j], pi[(j + 1) % 3]);
					if (edge_hash.find(MemoryMarshal.AsBytes(new ReadOnlySpan<Edge_Key>(in edge_key))) == 0)
					{
						edge_hash.add(MemoryMarshal.AsBytes(new ReadOnlySpan<Edge_Key>(in edge_key)), (nint)tri);
					}
				}
			}
		}
		int edges_found = 0;
		int edges_not_found = 0;
		{
			IVP_Compact_Ledge* ledge = hull;
			IVP_Compact_Triangle* tri = ledge->get_first_triangle();

			for (int t = ledge->get_n_triangles() - 1; t >= 0; tri = tri->get_next_tri(), t--)
			{
				p[0] = tri->get_edge(0)->get_start_point(ledge);
				p[1] = tri->get_edge(1)->get_start_point(ledge);
				p[2] = tri->get_edge(2)->get_start_point(ledge);
				for (int i = 0; i < 3; i++)
				{
					int ind = (int)point_hash.find(new ReadOnlySpan<byte>(p[i], sizeof(IVP_U_Float_Point)));
					pi[i] = ind;
				}
				triangle_key.set_tri(pi[0], pi[1], pi[2]);
				if (triangle_hash.find(MemoryMarshal.AsBytes(new ReadOnlySpan<Triangle_Key>(in triangle_key))) == 0)
				{
					tri->set_is_virtual(1);
				}

				for (int j = 0; j < 3; j++)
				{
					edge_key.set_edge(pi[j], pi[(j + 1) % 3]);
					if (edge_hash.find(MemoryMarshal.AsBytes(new ReadOnlySpan<Edge_Key>(in edge_key))) == 0)
					{
						tri->get_edge(j)->set_is_virtual(1);
						edges_not_found++;
					}
					else
					{
						edges_found++;
					}
				}
			}
		}
	}

	public IVP_Compact_Ledge* compile()
	{
		build_convex_hull();
		if (hull != null) set_rekursive_convex_hull();
		return hull;
	}
}
