using System;
using System.Runtime.InteropServices;

namespace Liberty.Physics;

public unsafe partial class IVP_Compact_Ledge_Generator
{
	public IVP_Compact_Ledge_Generator()
	{
	}

	public int prepare_compact_ledge(IVP_U_Vector<IVP_Triangle> triangles)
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
						e.start_point.tmp.compact_index = point_cnt;
						point_cnt++;
						point_hash.add_point(e.start_point);

						point_vec.add(e.start_point);
					}
				}
			}
		}
		edge_cnt = 0;
		edge_hash = new IVP_Hash(hash_size * 4, sizeof(int), -1);
		{
			int i;
			for (i = 0; i < n_triangles; i++)
			{
				IVP_Triangle tri = triangles.element_at(i);

				IVP_Compact_Triangle* c_tri = (IVP_Compact_Triangle*)NativeMemory.Alloc((nuint)sizeof(IVP_Compact_Triangle));
				*c_tri = new IVP_Compact_Triangle();
				c_tri->set_tri_index(tri.index);

				if (tri.pierced_triangle != null)
				{
					c_tri->set_pierce_index(tri.pierced_triangle.index);
				}
				else
				{
					IvpLog.Info("no valid pierce index!? Probably a backside triangle...\n");
				}

				c_tri->set_material_index(0);

				{
					int j;
					IVP_Tri_Edge edge = tri.three_edges[0];
					for (j = 0; j < 3; edge = edge.next, j++)
					{
						IVP_Compact_Edge* c_edge = c_tri->get_edge(j);
						c_edge->set_start_point_index(edge.start_point.tmp.compact_index);

						int edge_key = edge.serial;
						edge_hash.add(MemoryMarshal.AsBytes(new ReadOnlySpan<int>(in edge_key)), (nint)(i * 4 + j + 1));
						edge_cnt++;
					}
				}
				triangle_vec.add(c_tri);
			}
		}
		{
			int i;
			for (i = 0; i < n_triangles; i++)
			{
				int j;
				IVP_Triangle tri = triangles.element_at(i);
				IVP_Compact_Triangle* c_tri = triangle_vec.element_at(i);

				IVP_Tri_Edge e = tri.three_edges[0];
				for (j = 0; j < 3; e = e.next, j++)
				{
					IVP_Compact_Edge* c_edge = c_tri->get_edge(j);
					IVP_Tri_Edge opp = e.opposite;
					int opp_key = opp != null ? opp.serial : 0;
					int opp_index = (int)edge_hash.find(MemoryMarshal.AsBytes(new ReadOnlySpan<int>(in opp_key)));
					int rel_index = opp_index - (i * 4 + j + 1);
					c_edge->set_opposite_index(rel_index);
				}
			}
		}

		int size = 0;
		size += sizeof(IVP_Compact_Ledge);
		size += sizeof(IVP_Compact_Triangle) * n_triangles;
		size += sizeof(IVP_Compact_Poly_Point) * point_cnt;

		return size;
	}

	public void generate_compact_ledge(byte* mem)
	{

		IVP_Compact_Ledge* c_ledge = (IVP_Compact_Ledge*)mem;
		this.compact_ledge = c_ledge;
		c_ledge->c_ledge_init();
		c_ledge->n_triangles = (short)n_triangles;
		mem += sizeof(IVP_Compact_Ledge);

		int i;

		for (i = 0; i < n_triangles; i++)
		{
			NativeMemory.Copy(triangle_vec.element_at(i), mem, (nuint)sizeof(IVP_Compact_Triangle));
			mem += sizeof(IVP_Compact_Triangle);
		}

		c_ledge->set_offset_ledge_points((int)(mem - (byte*)c_ledge));
		for (i = 0; i < point_cnt; i++)
		{
			IVP_Compact_Poly_Point* cpp = (IVP_Compact_Poly_Point*)mem;
			cpp->hesse_val = 0.0f;
			cpp->set(in point_vec.element_at(i).base_point);
			mem += sizeof(IVP_Compact_Poly_Point);
		}

		c_ledge->set_is_compact(IVP_TRUE);
		c_ledge->set_size((int)(mem - (byte*)c_ledge));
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

		for (i = 0; i < n_triangles; i++)
		{
			NativeMemory.Free(triangle_vec.element_at(i));
		}
		triangle_vec.clear();
	}
}
