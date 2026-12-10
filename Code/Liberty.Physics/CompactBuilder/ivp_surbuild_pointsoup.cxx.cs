using System;
using System.Globalization;
using System.Runtime.InteropServices;

using static Liberty.Physics.ivp_surbuild_pointsoup_cxx;

namespace Liberty.Physics;

internal static class ivp_surbuild_pointsoup_cxx
{
	public struct point_hash_key2
	{
		public ushort offset_point1;
		public ushort offset_point2;
	}
}

public static unsafe partial class IVP_SurfaceBuilder_Pointsoup
{
	private static int get_offset_from_pointlist(IVP_Template_Point[] points, int length, IVP_U_Point* point)
	{
		int i;

		for (i = 0; i < length; i++)
		{
			if (
				points[i].k[0] == point->k[0] &&
				points[i].k[1] == point->k[1] &&
				points[i].k[2] == point->k[2])
			{
				return (i);
			}
		}

		return (0);
	}

	private static int get_offset_from_lineslist(IVP_Template_Line[] lines,
		int length,
		int pointnr1,
		int pointnr2,
		ref sbyte reverse)
	{
		int x;

		for (x = 0; x < length; x++)
		{
			if (
				(pointnr1 == lines[x].p[0])
				&& (pointnr2 == lines[x].p[1])
			)
			{
				reverse = 0;
				return ((ushort)x);
			}
			if (
				(pointnr1 == lines[x].p[1])
				&& (pointnr2 == lines[x].p[0])
			)
			{
				reverse = 1;
				return (x);
			}
		}

		return (0);
	}

	private static IVP_Template_Polygon planes_to_template(IVP_U_Vector_Ptr<IVP_U_Point> points,
		IVP_U_Vector<IVP_SurMan_PS_Plane> planes)
	{
		IVP_Template_Polygon templ = new IVP_Template_Polygon();

		int object_vertex_count = points.len();

		templ.n_points = 0;
		templ.points = new IVP_Template_Point[object_vertex_count];

		int x;
		for (x = 0; x < object_vertex_count; x++)
		{
			IVP_U_Point* point = points.element_at(x);

			if (get_offset_from_pointlist(templ.points, templ.n_points, point) == 0)
			{
				templ.points[templ.n_points].set(in *point);
				templ.n_points++;
			}
		}

		IVP_Hash lines_hash = new IVP_Hash(points.len() * 2, 2 * sizeof(ushort), 0);
		IVP_U_Vector<point_hash_key2> lines_vector = new IVP_U_Vector<point_hash_key2>();

		int face_count = planes.len();

		templ.n_surfaces = face_count;
		templ.surfaces = new IVP_Template_Surface[face_count];
		for (x = 0; x < face_count; x++) templ.surfaces[x] = new IVP_Template_Surface();

		templ.n_lines = 0;

		for (x = 0; x < face_count; x++)
		{
			IVP_SurMan_PS_Plane plane = planes.element_at(x);

			int face_vertex_count = plane.points.len();

			templ.surfaces[x].n_lines = face_vertex_count;

			for (int pointnr = 0; pointnr < face_vertex_count; pointnr++)
			{
				IVP_U_Point* point;

				ushort offset_point1, offset_point2;

				point = plane.points.element_at(pointnr);
				offset_point1 = (ushort)get_offset_from_pointlist(templ.points, templ.n_points, point);

				if (pointnr + 1 == face_vertex_count)
				{
					point = plane.points.element_at(0);
				}
				else
				{
					point = plane.points.element_at(pointnr + 1);
				}
				offset_point2 = (ushort)get_offset_from_pointlist(templ.points, templ.n_points, point);

				point_hash_key2 phk = default;
				if (offset_point2 < offset_point1)
				{
					phk.offset_point1 = offset_point1;
					phk.offset_point2 = offset_point2;
				}
				else
				{
					phk.offset_point1 = offset_point2;
					phk.offset_point2 = offset_point1;
				}

				ReadOnlySpan<byte> phk_key = MemoryMarshal.AsBytes(new ReadOnlySpan<point_hash_key2>(in phk));
				if (lines_hash.find(phk_key) == 0)
				{
					lines_hash.add(phk_key, 1);

					point_hash_key2 nphk = default;
					nphk.offset_point1 = offset_point1;
					nphk.offset_point2 = offset_point2;
					lines_vector.add(nphk);

					templ.n_lines++;
				}
			}
		}

		lines_hash = null;

		templ.lines = new IVP_Template_Line[templ.n_lines];
		for (x = 0; x < lines_vector.len(); x++)
		{
			point_hash_key2 pphk = lines_vector.element_at(x);
			templ.lines[x].p[0] = pphk.offset_point1;
			templ.lines[x].p[1] = pphk.offset_point2;
		}

		for (x = 0; x < face_count; x++)
		{
			IVP_SurMan_PS_Plane plane;

			plane = planes.element_at(x);

			templ.surfaces[x].templ_poly = templ;
			templ.surfaces[x].normal.set(in plane.base_point);
			templ.surfaces[x].lines = new ushort[templ.surfaces[x].n_lines];
			templ.surfaces[x].revert_line = new sbyte[templ.surfaces[x].n_lines];

			int punktezahl = templ.surfaces[x].n_lines;
			ushort[] offset_points = new ushort[punktezahl + 1];

			int y;
			for (y = 0; y < punktezahl; y++)
			{
				IVP_U_Point* point;

				point = plane.points.element_at(y);
				offset_points[y] = (ushort)get_offset_from_pointlist(templ.points, templ.n_points, point);
			}
			offset_points[y] = offset_points[0];

			for (int pointnr = 0; pointnr < punktezahl; pointnr++)
			{
				sbyte reverse = 0;
				int line_index = get_offset_from_lineslist(templ.lines, templ.n_lines,
					offset_points[pointnr], offset_points[pointnr + 1], ref reverse);
				templ.surfaces[x].lines[pointnr] = (ushort)line_index;
				templ.surfaces[x].revert_line[pointnr] = (sbyte)((reverse * (-1)) + 1);
			}

			offset_points = null;
		}

		return (templ);
	}

	private static IVP_Compact_Ledge* try_to_build_convex_ledge_from_qhull_result(IVP_U_Vector_Ptr<IVP_U_Point> points, ref IVP_BOOL skip_point, sbyte[] skip_list, sbyte[] use_list)
	{
		skip_point = IVP_FALSE;

		IVP_U_Vector<IVP_SurMan_PS_Plane> planes = new IVP_U_Vector<IVP_SurMan_PS_Plane>();
		IVP_U_Vector<int> point_indizes = new IVP_U_Vector<int>();

		facetT facet;
		for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
		{
			IVP_SurMan_PS_Plane plane = new IVP_SurMan_PS_Plane();
			planes.add(plane);
			for (int k = 0; k < qh.hull_dim; k++)
			{
				plane.base_point.k[k] = (float)(facet.normal[k]);
			}

			vertexT vertex;
			setT vertices;
			vertices = qh_facet3vertex(facet);
			point_indizes.remove_all();
			vertex = null;
			if (vertices != null) for (int vertexp = 0; (vertex = (vertexT)vertices.e[vertexp++].p) != null;)
			{
				int point_index = qh_pointid(vertex.point);
				point_indizes.add(point_index);
				plane.points.add(points.element_at(point_index));
				use_list[point_index]++;
			}
			IVP_DOUBLE area_sum = plane.get_area_size();
			IVP_DOUBLE qedge_sum = plane.get_qlen_of_all_edges();

			if (area_sum < 0)
			{
				plane.base_point.mult(-1);
				area_sum *= -1;
			}

			if (area_sum < 0.5 * P_MIN_EDGE_LEN * IVP_Inline_Math.ivp_sqrtf(qedge_sum))
			{
				IVP_DOUBLE max_dist = (float)(-1.0);
				int max_index = 0;
				int max_index2 = 0;
				for (int i0 = 0; i0 < point_indizes.len(); i0++)
				{
					int @in = point_indizes.element_at(i0);
					if (skip_list[@in] != 0) goto no_point_skipped;
					IVP_U_Point* p2 = plane.points.element_at(i0);
					IVP_DOUBLE dist = plane.points.element_at(0)->quad_distance_to(in *p2);
					if (dist > max_dist)
					{
						max_index = i0;
						max_dist = dist;
					}
				}
				max_dist = (float)(-1.0);
				{
					for (int i1 = 0; i1 < point_indizes.len(); i1++)
					{
						skip_point = IVP_TRUE;
						IVP_U_Point* p2 = plane.points.element_at(i1);
						IVP_DOUBLE dist = plane.points.element_at(max_index)->quad_distance_to(in *p2);
						if (dist > max_dist)
						{
							max_index2 = i1;
							max_dist = dist;
						}
					}
				}
				{
					for (int i2 = 0; i2 < point_indizes.len(); i2++)
					{
						if (i2 != max_index2 && i2 != max_index)
						{
							int @in = point_indizes.element_at(i2);
							skip_list[@in]++;

							break;
						}
					}
				}
			no_point_skipped:;
			}

			qh_settempfree(ref vertices);
		}

		IVP_Compact_Ledge* compact_ledge = null;
		if (skip_point == IVP_FALSE)
		{
			IVP_Template_Polygon templ = planes_to_template(points, planes);
			compact_ledge = IVP_SurfaceBuilder_Polygon_Convex.convert_template_to_ledge(templ);
			templ = null;
		}

		return compact_ledge;
	}

	private static IVP_Compact_Ledge* convert_pointsoup_to_compact_ledge_internal(IVP_U_Vector_Ptr<IVP_U_Point> points_in)
	{
		int dim = 3;

		IVP_U_Vector_Ptr<IVP_U_Point> points = new IVP_U_Vector_Ptr<IVP_U_Point>(points_in.len());
		coordT* points2 = (coordT*)p_calloc(points_in.len() * (dim + 1), sizeof(coordT));
		{
			IVP_I_Point_VHash point_hash = new IVP_I_Point_VHash(1024);
			int d = 0;
			for (int i = 0; i < points_in.len(); i++)
			{
				IVP_U_Point* p = points_in.element_at(i);
				IVP_U_Point* found_point = point_hash.find_point(p);
				if (found_point != null)
				{
					continue;
				}
				point_hash.add_point(p);
				points.add(p);
				points2[d + 0] = p->k[0];
				points2[d + 1] = p->k[1];
				points2[d + 2] = p->k[2];
				d += dim;
			}
		}

		int numpoints = points.len();
		sbyte[] skip_list = new sbyte[numpoints];
		sbyte[] use_list = new sbyte[numpoints];

		FILE outfile = null;
		FILE errfile = null;
		boolT ismalloc = False;

		string flags;

		IVP_Compact_Ledge* res = null;
		IVP_BOOL try_unjumbled = IVP_TRUE;
		IVP_BOOL qhull_free_flag = IVP_FALSE;
		for (IVP_DOUBLE random_eps = 1e-12f; random_eps < 0.02f;)
		{
			flags = "qhull Qs Pp C-0 W1e-14 E1.0e-18";
			int exitcode = 0;
			if (try_unjumbled != IVP_FALSE)
			{
				if (qhull_free_flag != IVP_FALSE) qh_freeqhull(False);
				exitcode = qh_new_qhull(dim, numpoints, points2, ismalloc, flags, outfile, errfile);
				qhull_free_flag = IVP_TRUE;
			}
			if (exitcode != 0 || try_unjumbled == IVP_FALSE)
			{
				if (ivp_debugmanager.is_debug_enabled(IVP_DM_SURBUILD_POINTSOUP) != IVP_FALSE)
				{
					ivp_debugmanager.dprint(IVP_DM_SURBUILD_POINTSOUP, "*** Qhull failed. Retrying with different parameters.\n");
				}

				flags = "qhull Qs QJ" + qh_printf_g(random_eps, 0, -1, true) + " C-0 Pp W1e-14 E1.0e-18";
				if (qhull_free_flag != IVP_FALSE) qh_freeqhull(False);
				exitcode = qh_new_qhull(dim, numpoints, points2, ismalloc, flags, outfile, errfile);
				qhull_free_flag = IVP_TRUE;
				if (exitcode != 0)
				{
					random_eps = (random_eps + 1e-12f) * 1.2f;
					try_unjumbled = IVP_FALSE;
					continue;
				}
			}

			IVP_BOOL skip_point = IVP_FALSE;

			use_list.AsSpan(0, numpoints).Clear();
			skip_list.AsSpan(0, numpoints).Clear();
			res = try_to_build_convex_ledge_from_qhull_result(points, ref skip_point, skip_list, use_list);

			if (res != null)
			{
				IVP_I_Point_VHash point_hash = new IVP_I_Point_VHash(1024);

				{
					for (int i = 0; i < points.len(); i++)
					{
						point_hash.add_point(points.element_at(i));
					}
				}

				int compact_ledge_num_points = (res->get_size() / 16) - (res->get_n_triangles()) - 1;

				{
					for (int i = 0; i < compact_ledge_num_points; i++)
					{
						IVP_Compact_Poly_Point* cpp = &((res->get_point_array())[i]);
						IVP_U_Point* associated_point = point_hash.find_point(cpp);

						if (associated_point != null)
						{
							cpp->hesse_val = associated_point->hesse_val;
						}
					}
				}

				break;
			}

			{
				int dest = 0;
				for (int x = 0; x < numpoints; x++)
				{
					if (use_list[x] != 0 && skip_list[x] == 0)
					{
						points2[3 * dest + 0] = points2[3 * x + 0];
						points2[3 * dest + 1] = points2[3 * x + 1];
						points2[3 * dest + 2] = points2[3 * x + 2];
						points.elems[dest] = points.elems[x];
						dest++;
					}
				}
				points.n_elems = (ushort)dest;
				if (numpoints == dest)
				{
					random_eps = (random_eps + 1e-12f) * 1.2f;
					try_unjumbled = IVP_FALSE;
				}
				numpoints = dest;
				if (numpoints == 3)
				{
					res = convert_pointsoup_to_compact_ledge(points);
				}
				if (numpoints <= 3)
				{
					break;
				}
			}
		}

		{
			qh_freeqhull(False);
			int curlong = 0, totlong = 0;
			qh_memfreeshort(ref curlong, ref totlong);

			p_free(points2);
			skip_list = null;
			use_list = null;
		}
		if (res == null)
		{
			if (ivp_debugmanager.is_debug_enabled(IVP_DM_SURBUILD_POINTSOUP) != IVP_FALSE)
			{
				ivp_debugmanager.dprint(IVP_DM_SURBUILD_POINTSOUP, "*** IVP_SurfaceBuilder_Pointsoup::convert_pointsoup_to_template_polygon - couldn't build convex hull! Skipping object...\n");
			}
		}
		if (ivp_debugmanager.is_debug_enabled(IVP_DM_SURBUILD_POINTSOUP) != IVP_FALSE)
		{
			ivp_debugmanager.dprint(IVP_DM_SURBUILD_POINTSOUP, "*** Done with convex pointsoup.\n\n");
		}
		return res;
	}

	public static void cleanup()
	{
		if (single_tri_ledge != null)
		{
			ivp_free_aligned(single_tri_ledge);
		}
		single_tri_ledge = null;
	}

	public static IVP_Compact_Ledge* convert_triangle_to_compace_ledge(IVP_U_Point* p0, IVP_U_Point* p1, IVP_U_Point* p2)
	{
		if (single_tri_ledge == null)
		{
			IVP_Template_Ledge_Polygon_Soup ledge_templ = new IVP_Template_Ledge_Polygon_Soup();
			IVP_Template_Triangle[] templ_tri = new IVP_Template_Triangle[1];

			templ_tri[0].tri_points[0].set(0, 0, 1);
			templ_tri[0].tri_points[1].set(0, 1, 0);
			templ_tri[0].tri_points[2].set(0, 0, -1);

			ledge_templ.ledge_is_open = IVP_FALSE;
			ledge_templ.n_templ_triangles = 2;
			ledge_templ.templ_triangles_array = templ_tri;
			single_tri_ledge = IVP_SurfaceBuilder_Polygon_Convex.convert_templateledgepolygonsoup_to_ledge(ledge_templ);
		}

		IVP_U_Hesse th = default; th.inline_set_vert_to_area_defined_by_three_points(in *p0, in *p1, in *p2);
		if (th.quad_length() < P_DOUBLE_RES) return null;

		IVP_Compact_Ledge* cl = (IVP_Compact_Ledge*)ivp_malloc_aligned(single_tri_ledge->get_size(), 16);
		NativeMemory.Copy(single_tri_ledge, cl, (nuint)single_tri_ledge->get_size());

		IVP_Compact_Poly_Point* pa = cl->get_point_array();
		pa[0].set(in *p0);
		pa[1].set(in *p1);
		pa[2].set(in *p2);
		return cl;
	}

	public static IVP_Compact_Ledge* convert_pointsoup_to_compact_ledge(IVP_U_Vector_Ptr<IVP_U_Point> points)
	{
		int n_points = points.len();

		IVP_Compact_Ledge* ledge = null;
		if (n_points == 3)
		{
			ledge = convert_triangle_to_compace_ledge(points.element_at(0), points.element_at(1), points.element_at(2));
		}
		else if (n_points > 3)
		{
			ledge = IVP_SurfaceBuilder_Pointsoup.convert_pointsoup_to_compact_ledge_internal(points);
		}
		return ledge;
	}
}

public unsafe partial class IVP_SurMan_PS_Plane
{
	public IVP_DOUBLE get_area_size()
	{
		IVP_DOUBLE sum = (float)(0.0);
		IVP_U_Point* p0 = points.element_at(0);
		for (int i = 0; i < points.len(); i++)
		{
			int @in = (i + 1) % points.len();
			IVP_U_Point* a = points.element_at(i);
			IVP_U_Point* b = points.element_at(@in);
			IVP_U_Point diff0 = default; diff0.subtract(in *b, in *a);
			IVP_U_Point diff1 = default; diff1.subtract(in *a, in *p0);
			IVP_U_Point cross = default; cross.calc_cross_product(in diff0, in diff1);
			sum += cross.dot_product(in this.base_point);
		}
		return sum;
	}

	public IVP_DOUBLE get_qlen_of_all_edges()
	{
		IVP_DOUBLE sum = (float)(0.0);
		for (int i = 0; i < points.len(); i++)
		{
			int @in = (i + 1) % points.len();
			IVP_U_Point* a = points.element_at(i);
			IVP_U_Point* b = points.element_at(@in);
			sum += a->quad_distance_to(in *b);
		}
		return sum;
	}
}
