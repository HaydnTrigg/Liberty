using System.Collections.Generic;

namespace Liberty.Physics;

public partial class IVP_Compact_Ledge_Generator
{
	public IVP_Compact_Ledge_Generator()
	{
	}

	public IVP_Compact_Ledge generate_compact_ledge(IVP_U_Vector<IVP_Triangle> triangles)
	{
		this.orig_triangles = triangles;
		n_triangles = triangles.len();

		int hash_size = 16;
		while (hash_size < (n_triangles * 3) / 2)
		{
			hash_size = hash_size << 1;
		}
		point_hash = new IVP_point_hash(hash_size);

		{
			int i;
			for (i = 0; i < n_triangles; i++)
			{
				IVP_Triangle tri = triangles.element_at(i);
				tri.index = i;

				int j;
				IVP_Tri_Edge e = tri.three_edges[0];
				for (j = 0; j < 3; e = e.next, j++)
				{
					if (point_hash.find_point(e.start_point) == null)
					{
						e.start_point.compact_index = point_cnt;
						point_cnt++;
						point_hash.add_point(e.start_point);

						point_vec.add(e.start_point);
					}
				}
			}
		}

		IVP_Compact_Poly_Point[] points = new IVP_Compact_Poly_Point[point_cnt];
		for (int i = 0; i < point_cnt; i++)
		{
			ref IVP_Compact_Poly_Point cpp = ref points[i];
			cpp.hesse_val = 0.0f;
			cpp.set(in point_vec.element_at(i).base_point);
		}
		IVP_Compact_Ledge c_ledge = new IVP_Compact_Ledge(n_triangles, points, 0);

		edge_hash = new Dictionary<IVP_Tri_Edge, IVP_Compact_Edge>(hash_size * 4);
		{
			int i;
			for (i = 0; i < n_triangles; i++)
			{
				IVP_Triangle tri = triangles.element_at(i);

				IVP_Compact_Triangle c_tri = c_ledge.get_triangle(i);

				if (tri.pierced_triangle != null)
				{
					c_tri.set_pierce_index(tri.pierced_triangle.index);
				}
				else
				{
					IvpLog.Info("no valid pierce index!? Probably a backside triangle...\n");
				}

				c_tri.set_material_index(0);

				{
					int j;
					IVP_Tri_Edge edge = tri.three_edges[0];
					for (j = 0; j < 3; edge = edge.next, j++)
					{
						IVP_Compact_Edge c_edge = c_tri.get_edge(j);
						c_edge.set_start_point_index(edge.start_point.compact_index);

						edge_hash.Add(edge, c_edge);
					}
				}
			}
		}
		{
			int i;
			for (i = 0; i < n_triangles; i++)
			{
				int j;
				IVP_Triangle tri = triangles.element_at(i);
				IVP_Compact_Triangle c_tri = c_ledge.get_triangle(i);

				IVP_Tri_Edge e = tri.three_edges[0];
				for (j = 0; j < 3; e = e.next, j++)
				{
					IVP_Compact_Edge c_edge = c_tri.get_edge(j);
					IVP_Tri_Edge opp = e.opposite;
					c_edge.set_opposite(opp != null ? edge_hash.GetValueOrDefault(opp) : null);
				}
			}
		}

		return c_ledge;
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		int i;

		for (i = 0; i < n_triangles; i++)
		{
			IVP_Triangle tri = orig_triangles.element_at(i);
			tri.calc_hesse();
		}

		point_vec.clear();
		point_hash = null;

		edge_hash = null;
	}
}
