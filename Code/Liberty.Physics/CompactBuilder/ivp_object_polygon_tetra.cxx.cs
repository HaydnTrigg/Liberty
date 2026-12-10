using System;
using System.Globalization;
using System.Runtime.InteropServices;

using static Liberty.Physics.ivp_object_polygon_tetra_cxx;

namespace Liberty.Physics;

internal static class ivp_object_polygon_tetra_cxx
{

	public const float P_CROSS_EPS = 0.0001f;
	public const float P_CROSS_EPS_QUAD = (P_CROSS_EPS * P_CROSS_EPS);

	public const float IVP_MAX_SCAL_VAL = -1E-6f;

	public static int p_count_reachable(P_Sur_2D_Point i_point)
	{
		int reached_counter = 0;

		P_Sur_2D_Point point;
		for (point = i_point; point != null && point.was_reached == 0; point = point.line_ref.end_point)
		{
			point.was_reached = 1;
			reached_counter++;
		}
		return reached_counter;
	}

	public static IVP_DOUBLE p_ab_quad_length(P_Sur_2D_Point pa, P_Sur_2D_Point pb, P_Sur_2D_Point pc)
	{
		return pc.base_point.quad_distance_to(in pa.base_point) + pc.base_point.quad_distance_to(in pb.base_point);
	}

	public static void ivp_check_for_opposite(IVP_Hash hash, IVP_U_Vector<IVP_Tri_Edge> hash_edges, IVP_Poly_Point p0, IVP_Poly_Point p1, IVP_Tri_Edge edge)
	{
		Span<int> hashval = stackalloc int[2];
		if (p0.serial < p1.serial)
		{
			hashval[0] = p0.serial;
			hashval[1] = p1.serial;
		}
		else
		{
			hashval[0] = p1.serial;
			hashval[1] = p0.serial;
		}
		IVP_Tri_Edge edge2;
		nint edge2_index = hash.find(MemoryMarshal.AsBytes(hashval));
		edge2 = edge2_index != 0 ? hash_edges.element_at((int)edge2_index - 1) : null;
		if (edge2 == null)
		{
			hash_edges.add(edge);
			hash.add(MemoryMarshal.AsBytes(hashval), hash_edges.len());
		}
		else
		{
			edge.opposite = edge2;
			edge2.opposite = edge;
		}
	}

	public static void p_link_triangle_self(IVP_Triangle tri)
	{
		int i;
		for (i = 0; i < 3; i++)
		{
			tri.three_edges[i].triangle = tri;
			tri.three_edges[i].behind = tri.three_edges[i];
			tri.three_edges[i].opposite = tri.three_edges[i].other_side();
		}
	}
}

public partial class IVP_Triangle
{
	public void calc_hesse()
	{
		IVP_Poly_Point p0, p1, p2;

		p0 = this.three_edges[0].start_point;
		p1 = this.three_edges[0].next.start_point;
		p2 = this.three_edges[0].prev.start_point;

		this.tmp.gen.hesse.calc_hesse(in p0.base_point, in p2.base_point, in p1.base_point);
		this.tmp.gen.hesse.normize_hesse();
	}

	public IVP_Triangle()
	{
		next = prev = other_side = null;
		pierced_triangle = null;
		flags.is_terminal = 0;
		flags.is_hidden = 0;
		ivp_surface = null;
		three_edges[0] = new IVP_Tri_Edge();
		three_edges[1] = new IVP_Tri_Edge();
		three_edges[2] = new IVP_Tri_Edge();
	}
}

public partial class IVP_Tri_Edge
{
	public IVP_Tri_Edge other_side()
	{
		int i;
		if (this.triangle.other_side == null) return null;
		int e = 0;
		for (i = 2; i >= 0; i--)
		{
			if (this.triangle.other_side.three_edges[e].next.start_point == this.start_point) return this.triangle.other_side.three_edges[e];
			e++;
		}
		return null;
	}
}

public partial class P_Sur_2D_Triangle
{
	public P_Sur_2D_Triangle(int pn0, int pn1, int pn2)
	{
		point_nums[0] = pn0;
		point_nums[1] = pn1;
		point_nums[2] = pn2;
	}
}

public partial class P_Sur_2D_Point
{
	public P_Sur_2D_Point(int i_point_num)
	{
		point_num = i_point_num;
	}
}

public partial class P_Sur_2D_Line
{
	public P_Sur_2D_Line(P_Sur_2D_Point sp, P_Sur_2D_Point ep)
	{
		start_point = sp;
		end_point = ep;

		if (sp != null && ep != null)
		{
			this.delta_x = ep.base_point.k[0] - sp.base_point.k[0];
			this.delta_y = ep.base_point.k[1] - sp.base_point.k[1];
		}
	}

	public int point_lies_to_the_left(in IVP_U_Point i_point)
	{
		IVP_DOUBLE hesse_dist = this.hesse_dist_to_point(in i_point);
		if (hesse_dist <= P_DOUBLE_EPS) return 0;
		if (hesse_dist <= P_Pop_Too_Flat_Eps) return 2;
		return 1;
	}

	public int has_points(P_Sur_2D_Point point_a, P_Sur_2D_Point point_b = null)
	{
		if (point_b == null)
		{
			if ((start_point == point_a) || (end_point == point_a)) return 1;
			return 0;
		}

		if ((start_point == point_a) && (end_point == point_b)) return 1;
		if ((end_point == point_a) && (start_point == point_b)) return 1;
		return 0;
	}

	public IVP_DOUBLE dist_to_point(in IVP_U_Point i_point)
	{

		IVP_DOUBLE norm = delta_y * delta_y + delta_x * delta_x;
		if (norm < P_DOUBLE_EPS)
		{
			IVP_DOUBLE dx = this.start_point.base_point.k[0] - i_point.k[0];
			IVP_DOUBLE dy = this.start_point.base_point.k[1] - i_point.k[1];
			return dx * dx + dy * dy;
		}

		IVP_DOUBLE hesse_dist = delta_y * (start_point.base_point.k[0] - i_point.k[0]) +
			delta_x * (i_point.k[1] - start_point.base_point.k[1]);

		return hesse_dist / IVP_Inline_Math.sqrtd(norm);
	}

	public IVP_DOUBLE hesse_dist_to_point(in IVP_U_Point i_point)
	{

		IVP_DOUBLE hesse_dist = delta_y * (start_point.base_point.k[0] - i_point.k[0]) +
			delta_x * (i_point.k[1] - start_point.base_point.k[1]);

		return hesse_dist;
	}

	public int point_lies_in_interval(in IVP_U_Point i_point)
	{

		IVP_DOUBLE line_abs_delta = IVP_Inline_Math.fabsd(delta_x);
		if (line_abs_delta > P_DOUBLE_EPS)
		{
			int dx = (delta_x > 0) ? 1 : -1;
			IVP_DOUBLE point_delta = (i_point.k[0] - start_point.base_point.k[0]) * dx;
			if (point_delta > P_CROSS_EPS && point_delta < line_abs_delta - P_CROSS_EPS)
			{
				return 1;
			}
			return 0;
		}

		line_abs_delta = IVP_Inline_Math.fabsd(delta_y);
		if (line_abs_delta > P_DOUBLE_EPS)
		{
			int dy = (delta_y > 0) ? 1 : -1;
			IVP_DOUBLE point_delta = (i_point.k[1] - start_point.base_point.k[1]) * dy;
			if (point_delta > P_CROSS_EPS && point_delta < line_abs_delta - P_CROSS_EPS)
			{
				return 1;
			}
			return 0;
		}

		return 0;
	}

	public int overlaps_with_line(P_Sur_2D_Line line_v)
	{
		const float P_OVERLAP_EPS = 1E-8f;
		P_Sur_2D_Line line_u = this;

		IVP_DOUBLE line_abs_delta = IVP_Inline_Math.fabsd(delta_x);
		if (line_abs_delta > P_OVERLAP_EPS)
		{
			IVP_DOUBLE u_lower, u_higher;
			if (delta_x > 0.0f)
			{
				u_lower = line_u.start_point.base_point.k[0];
				u_higher = line_u.end_point.base_point.k[0];
			}
			else
			{
				u_lower = line_u.end_point.base_point.k[0];
				u_higher = line_u.start_point.base_point.k[0];
			}
			u_lower += P_OVERLAP_EPS;
			u_higher -= P_OVERLAP_EPS;
			IVP_DOUBLE v_start = line_v.start_point.base_point.k[0];
			IVP_DOUBLE v_end = line_v.end_point.base_point.k[0];

			if (((v_start <= u_lower) && (v_end <= u_lower)) ||
				((v_start >= u_higher) && (v_end >= u_higher)))
			{
				return 0;
			}
			return 1;
		}

		line_abs_delta = IVP_Inline_Math.fabsd(delta_y);
		if (line_abs_delta > P_OVERLAP_EPS)
		{
			IVP_DOUBLE u_lower, u_higher;
			if (delta_y > 0.0f)
			{
				u_lower = line_u.start_point.base_point.k[1];
				u_higher = line_u.end_point.base_point.k[1];
			}
			else
			{
				u_lower = line_u.end_point.base_point.k[1];
				u_higher = line_u.start_point.base_point.k[1];
			}
			u_lower += P_OVERLAP_EPS;
			u_higher -= P_OVERLAP_EPS;
			IVP_DOUBLE v_start = line_v.start_point.base_point.k[1];
			IVP_DOUBLE v_end = line_v.end_point.base_point.k[1];

			if (((v_start <= u_lower) && (v_end <= u_lower)) ||
				((v_start >= u_higher) && (v_end >= u_higher)))
			{
				return 0;
			}
			return 1;
		}

		return line_v.point_lies_in_interval(in line_u.start_point.base_point);
	}

	public int is_crossing_line(P_Sur_2D_Line line_v)
	{

		P_Sur_2D_Line line_u = this;

		const float DET_EPS = 0.000000001f;

		IVP_DOUBLE D = line_v.delta_x * line_u.delta_y - line_u.delta_x * line_v.delta_y;
		if (IVP_Inline_Math.fabsd(D) < DET_EPS)
		{
			if (IVP_Inline_Math.fabsd(line_u.dist_to_point(in line_v.start_point.base_point)) < P_CROSS_EPS_QUAD)
			{
				if (line_u.overlaps_with_line(line_v) != 0)
				{
					return 1;
				}
				else
				{
					return 0;
				}
			}
			else
			{
				return 0;
			}
		}

		if ((line_u.start_point == line_v.end_point) ||
			(line_u.start_point == line_v.start_point) ||
			(line_u.end_point == line_v.start_point) ||
			(line_u.end_point == line_v.end_point))
		{
			return 0;
		}

		IVP_DOUBLE o_dx = line_v.start_point.base_point.k[0] - line_u.start_point.base_point.k[0];
		IVP_DOUBLE o_dy = line_v.start_point.base_point.k[1] - line_u.start_point.base_point.k[1];

		IVP_DOUBLE left_border, right_border;
		if (D > 0.0f)
		{
			left_border = 0.0f;
			right_border = D;
		}
		else
		{
			left_border = D;
			right_border = 0.0f;
		}

		IVP_DOUBLE u_t = line_v.delta_x * o_dy - line_v.delta_y * o_dx;
		if (u_t < left_border || u_t > right_border)
		{
			return 0;
		}
		IVP_DOUBLE v_t = line_u.delta_x * o_dy - o_dx * line_u.delta_y;
		if (v_t < left_border || v_t > right_border)
		{
			return 0;
		}
		return 1;
	}
}

public partial class P_Sur_2D
{
	public P_Sur_2D(IVP_Object_Polygon_Tetra tetras_, IVP_Template_Surface sur)
	{
		orig_tetras = tetras_;
		orig_surface = sur;
	}

	public string calc_line_representation()
	{
		IVP_Template_Surface sur = this.orig_surface;
		if (sur == null)
		{
			return "calc_line_representation: no orig_surface specified!\n";
		}

		IVP_Object_Polygon_Tetra pop = orig_tetras;

		ref IVP_U_Point hesse = ref sur.normal;
		int max_koord = 0;
		IVP_DOUBLE max_koord_val = IVP_Inline_Math.fabsd(hesse.k[0]);
		if (IVP_Inline_Math.fabsd(hesse.k[1]) > max_koord_val)
		{
			max_koord_val = IVP_Inline_Math.fabsd(hesse.k[1]);
			max_koord = 1;
		}
		if (IVP_Inline_Math.fabsd(hesse.k[2]) > max_koord_val)
		{
			max_koord_val = IVP_Inline_Math.fabsd(hesse.k[2]);
			max_koord = 2;
		}

		int td_k0, td_k1;
		switch (max_koord)
		{
			case 0:
				td_k0 = 1; td_k1 = 2;
				break;
			case 1:
				td_k0 = 0; td_k1 = 2;
				break;
			case 2:
				td_k0 = 0; td_k1 = 1;
				break;
			default:
				td_k0 = td_k1 = 0;
				throw ivp_fatal_error();
		}

		int trafo_is_mirrored = 0;
		if (hesse.k[max_koord] < 0.0f) trafo_is_mirrored = 1;

		if (max_koord == 1) trafo_is_mirrored = 1 - trafo_is_mirrored;

		P_Sur_2D_Point[] point_hash_array = new P_Sur_2D_Point[pop.n_points];
		this.line_array = null;
		this.line_array = new P_Sur_2D_Line[sur.n_lines];
		this.point_array = null;
		this.point_array = new P_Sur_2D_Point[sur.n_lines];
		int point_count = 0;
		int i;
		for (i = sur.n_lines - 1; i >= 0; --i)
		{
			int line_num = sur.lines[i];
			ref IVP_Template_Line line = ref pop.template_polygon.lines[line_num];

			int revert = sur.revert_line[i];
			if (trafo_is_mirrored != 0) revert = 1 - revert;
			int start_point_num = line.p[revert];
			int end_point_num = line.p[1 - revert];

			P_Sur_2D_Point start_point = point_hash_array[start_point_num];
			if (start_point == null)
			{
				start_point = new P_Sur_2D_Point(start_point_num);
				point_hash_array[start_point_num] = start_point;
				point_array[point_count++] = start_point;
			}
			start_point.base_point.set(pop.points[start_point_num].base_point.k[td_k0],
				pop.points[start_point_num].base_point.k[td_k1], 0.0f);

			P_Sur_2D_Point end_point = point_hash_array[end_point_num];
			if (end_point == null)
			{
				end_point = new P_Sur_2D_Point(end_point_num);
				point_hash_array[end_point_num] = end_point;
				point_array[point_count++] = end_point;
			}
			end_point.base_point.set(pop.points[end_point_num].base_point.k[td_k0],
				pop.points[end_point_num].base_point.k[td_k1], 0.0f);

			P_Sur_2D_Line td_line = new P_Sur_2D_Line(start_point, end_point);
			start_point.line_ref = td_line;
			this.lines.insert(td_line);
			this.line_array[i] = td_line;
		}

		point_hash_array = null;

		return IVP_NO_ERROR;
	}

	public string calc_triangle_representation()
	{
		int having_islands = 0;
		int triangle_count = 0;
		int n_lines = this.orig_surface.n_lines;
		int reached_points_counter = p_count_reachable(this.lines.first.start_point);

		IVP_U_Min_Hash ab_min_hash = new IVP_U_Min_Hash(16);
		P_Sur_2D_Line td_base_line;

		if (reached_points_counter < n_lines)
		{
			having_islands = 1;
		}
		having_islands = 1;

		P_Sur_2D_Line td_ca_line = null;
		P_Sur_2D_Line td_bc_line = null;

		int wrong_flag = 0;
		int loop_counter = 0;
		while ((td_base_line = this.lines.first) != null)
		{
			if (loop_counter++ > 100)
			{
				P_Sur_2D_Line td_point_line1;
				for (td_point_line1 = this.lines.first; td_point_line1 != null; td_point_line1 = td_point_line1.next)
				{
					P_Sur_2D_Point point_c = td_point_line1.start_point;
					IvpLog.Info(string.Create(CultureInfo.InvariantCulture,
						$"  {(double)point_c.base_point.k[0]:F6} {(double)point_c.base_point.k[1]:F6} {(double)point_c.base_point.k[2]:F6}\n"));
				}
				return "Cannot convert";
			}
			while (ab_min_hash.find_min_elem() != null)
			{
				ab_min_hash.remove_min();
			}
			P_Sur_2D_Point point_a = td_base_line.start_point;
			P_Sur_2D_Point point_b = td_base_line.end_point;
			P_Sur_2D_Line td_point_line;
			for (td_point_line = this.lines.first; td_point_line != null; td_point_line = td_point_line.next)
			{
				P_Sur_2D_Point point_c = td_point_line.start_point;
				ab_min_hash.add(td_point_line, p_ab_quad_length(point_a, point_b, point_c));
			}

			for (td_point_line = (P_Sur_2D_Line)ab_min_hash.find_min_elem();
				td_point_line != null;
				ab_min_hash.remove_min(), td_point_line = (P_Sur_2D_Line)ab_min_hash.find_min_elem())
			{
				if (td_point_line == td_base_line) continue;
				if (td_point_line.start_point == td_base_line.end_point) continue;

				P_Sur_2D_Point point_c = td_point_line.start_point;

				int dist_flag;
				if ((dist_flag = td_base_line.point_lies_to_the_left(in point_c.base_point)) == 0)
				{
					continue;
				}

				int skip_this_point = 0;

				td_ca_line = new P_Sur_2D_Line(point_c, point_a);
				td_bc_line = new P_Sur_2D_Line(point_b, point_c);

				P_Sur_2D_Line td_cross_line;
				for (td_cross_line = this.lines.first; td_cross_line != null; td_cross_line = td_cross_line.next)
				{
					if (td_cross_line.has_points(point_c, point_a) == 0)
					{
						if (td_cross_line.is_crossing_line(td_ca_line) != 0)
						{
							skip_this_point = 1;
							break;
						}
					}

					if (td_cross_line.has_points(point_b, point_c) == 0)
					{
						if (td_cross_line.is_crossing_line(td_bc_line) != 0)
						{
							skip_this_point = 1;
							break;
						}
					}
				}
				if (skip_this_point != 0)
				{
					if (ab_min_hash.find_min_elem() == null)
					{
						IvpLog.Info("Couldn't find a matching point to baseline!\n");
						throw ivp_fatal_error();
					}
					continue;
				}

				if (having_islands != 0)
				{
					P_Sur_2D_Line td_inside_line;
					for (td_inside_line = this.lines.first; td_inside_line != null; td_inside_line = td_inside_line.next)
					{
						P_Sur_2D_Point sp = td_inside_line.start_point;
						if (td_base_line.point_lies_to_the_left(in sp.base_point) != 0 &&
							td_bc_line.point_lies_to_the_left(in sp.base_point) != 0 &&
							td_ca_line.point_lies_to_the_left(in sp.base_point) != 0)
						{
							skip_this_point = 1;
							break;
						}
					}
				}
				if (skip_this_point != 0)
				{
					if (td_point_line.next == null)
					{
						IvpLog.Info("Couldn't find a matching point to baseline!\n");
						throw ivp_fatal_error();
					}
					continue;
				}

				P_Sur_2D_Triangle triang = new P_Sur_2D_Triangle(point_a.point_num,
					point_c.point_num,
					point_b.point_num);
				this.triangles.insert(triang);
				triangle_count++;

				this.lines.remove(td_base_line);

				P_Sur_2D_Line td_ident_line;
				P_Sur_2D_Line td_ident_line_next;
				int ca_removed = 0;
				int bc_removed = 0;
				td_base_line = null;

				for (td_ident_line = this.lines.first; td_ident_line != null; td_ident_line = td_ident_line_next)
				{
					td_ident_line_next = td_ident_line.next;
					if (td_ident_line.has_points(point_c, point_a) != 0)
					{
						this.lines.remove(td_ident_line);
						ca_removed = 1;
						td_ident_line = null;
					}
					if (td_ident_line != null && td_ident_line.has_points(point_c, point_b) != 0)
					{
						this.lines.remove(td_ident_line);
						bc_removed = 1;
						td_ident_line = null;
					}
				}

				if (ca_removed == 0)
				{
					P_Sur_2D_Line td_new_line = new P_Sur_2D_Line(point_a, point_c);
					this.lines.insert(td_new_line);
				}
				if (bc_removed == 0)
				{
					P_Sur_2D_Line td_new_line = new P_Sur_2D_Line(point_c, point_b);
					this.lines.insert(td_new_line);
				}

				break;
			}
		}

		td_ca_line = null;
		td_bc_line = null;

		if (wrong_flag != 0)
		{
			return "something went wrong in calc_triangle_representation! break...\n";
		}
		return IVP_NO_ERROR;
	}
}

public partial class IVP_Object_Polygon_Tetra
{
	public IVP_Object_Polygon_Tetra(IVP_Template_Polygon i_temp_pop)
	{
		this.template_polygon = i_temp_pop;

		this.n_points = i_temp_pop.n_points;
		this.points = new IVP_Poly_Point[this.n_points];
		int i;
		for (i = 0; i < this.n_points; i++)
		{
			this.points[i] = new IVP_Poly_Point();
			ref IVP_U_Point p = ref i_temp_pop.points[i];
			this.points[i].base_point.set(in p);
			this.points[i].l_tetras = this;
		}

		this.n_surfaces = i_temp_pop.n_surfaces;
		this.surfaces = new IVP_Poly_Surface[this.n_surfaces];
		for (i = 0; i < this.n_surfaces; i++)
		{
			this.surfaces[i] = new IVP_Poly_Surface();
			this.surfaces[i].set(i_temp_pop.surfaces[i], this);
		}

		template_polygon = null;
	}

	public string make_triangles()
	{
		int n_edges;
		IVP_Template_Surface sur;
		IVP_Poly_Point po, po2, po3;
		IVP_Triangle tri;
		IVP_Hash hash;
		IVP_Template_Polygon templ = template_polygon;
		int num_of_edges;

		n_edges = 0;
		num_of_edges = 6 * (templ.n_points - 2);
		hash = new IVP_Hash(num_of_edges , 2 * sizeof(int) , 0 );
		IVP_U_Vector<IVP_Tri_Edge> hash_edges = new IVP_U_Vector<IVP_Tri_Edge>();
		{
			int i;
			int s;
			IVP_Tri_Edge edge;
			for (i = templ.n_surfaces - 1, s = 0; i >= 0; i--, s++)
			{
				sur = templ.surfaces[s];
				P_Sur_2D td_sur = new P_Sur_2D(this, sur);
				string error = td_sur.calc_line_representation();
				if (error != null)
				{
					IvpLog.Info($"make_triangles:calc_line_representation: {error}\n");
					return "No 2d representation";
				}
				error = td_sur.calc_triangle_representation();
				if (error != null)
				{
					IvpLog.Info($"make_triangles:calc_triangle_representation: {error}\n");
					return "no 3d representation";
				}

				P_Sur_2D_Triangle td_tri;

				for (td_tri = td_sur.triangles.first; td_tri != null; td_tri = td_tri.next)
				{
					po = this.points[td_tri.point_nums[2]];
					po2 = this.points[td_tri.point_nums[1]];
					po3 = this.points[td_tri.point_nums[0]];

					{
						ref IVP_U_Point hesse = ref sur.normal;
						IVP_U_Point v0 = default, v1 = default;
						v0.subtract(in po2.base_point, in po.base_point);
						v1.subtract(in po3.base_point, in po.base_point);
						IVP_U_Point cross = default;
						cross.calc_cross_product(in v0, in v1);
						IVP_DOUBLE scal = cross.dot_product(in hesse);
						if (scal < 0.0f)
						{
							IVP_Poly_Point h = po3;
							po3 = po2;
							po2 = h;
						}
					}

					tri = new IVP_Triangle();
					this.triangles.insert(tri);
					tri.flags.is_terminal = 1;
					int sur_index = sur.get_surface_index();
					tri.ivp_surface = surfaces[sur_index];
					tri.flags.is_hidden = 0;

					edge = tri.three_edges[0];
					n_edges += 3;

					edge.start_point = po;
					edge.triangle = tri;
					edge.next = tri.three_edges[1];
					edge.prev = tri.three_edges[2];
					edge.behind = null;
					ivp_check_for_opposite(hash, hash_edges, po, po2, edge);

					edge = tri.three_edges[1];
					edge.start_point = po2;
					edge.triangle = tri;
					edge.next = tri.three_edges[2];
					edge.prev = tri.three_edges[0];
					edge.behind = null;
					ivp_check_for_opposite(hash, hash_edges, po2, po3, edge);

					edge = tri.three_edges[2];
					edge.start_point = po3;
					edge.triangle = tri;
					edge.next = tri.three_edges[0];
					edge.prev = tri.three_edges[1];
					edge.behind = null;
					ivp_check_for_opposite(hash, hash_edges, po3, po, edge);
				}
				td_sur = null;
			}
			hash = null;
		}

		IVP_Triangle otri;
		for (otri = this.triangles.first; otri != null; otri = otri.next)
		{
			tri = new IVP_Triangle();
			this.triangles.insert(tri);
			tri.flags.is_terminal = 1;
			tri.ivp_surface = null;
			tri.flags.is_hidden = 1;
			tri.other_side = otri;
			otri.other_side = tri;

			n_edges += 3;

			int i;
			for (i = 2; i >= 0; i--)
			{
				IVP_Tri_Edge edge = tri.three_edges[i];
				edge.start_point = otri.three_edges[i].next.start_point;
				edge.triangle = tri;
				edge.next = tri.three_edges[(i + 2) % 3];
				edge.prev = tri.three_edges[(i + 1) % 3];
				edge.behind = otri.three_edges[i].opposite;
				IVP_Tri_Edge opp = edge.other_side().opposite.other_side();
				if (opp != null)
				{
					edge.opposite = opp;
					opp.opposite = edge;
				}
				otri.three_edges[i].opposite.behind = tri.three_edges[i];
			}
			for (i = 2; i >= 0; i--)
			{
				IVP_Tri_Edge edge = tri.three_edges[i];
				this.add_edge_into_point_to_edge_hash(edge);
			}
		}
		return null;
	}

	private void add_edge_into_point_to_edge_hash(IVP_Tri_Edge edge)
	{
		Span<int> p = stackalloc int[2];
		int hp;

		p[0] = edge.start_point.serial;
		p[1] = edge.next.start_point.serial;

		if (p[0] > p[1])
		{
			hp = p[0]; p[0] = p[1]; p[1] = hp;
		}
		if (this.points_to_edge_hash.find(MemoryMarshal.AsBytes(p)) != 0)
		{
			return;
		}
		this.points_to_edge_hash.add(MemoryMarshal.AsBytes(p), edge.serial);
	}

	public static IVP_Triangle generate_double_triangle(IVP_Poly_Point p1, IVP_Poly_Point p2, IVP_Poly_Point p3)
	{
		IVP_Triangle tri_a = new IVP_Triangle();
		IVP_Triangle i_tri_a = new IVP_Triangle();

		IVP_Tri_Edge e0 = tri_a.three_edges[0];
		IVP_Tri_Edge e1 = tri_a.three_edges[1];
		IVP_Tri_Edge e2 = tri_a.three_edges[2];

		IVP_Tri_Edge i_e0 = i_tri_a.three_edges[0];
		IVP_Tri_Edge i_e1 = i_tri_a.three_edges[1];
		IVP_Tri_Edge i_e2 = i_tri_a.three_edges[2];

		e0.next = e1; e0.prev = e2; e0.start_point = p1; e0.triangle = tri_a;
		e1.next = e2; e1.prev = e0; e1.start_point = p2; e1.triangle = tri_a;
		e2.next = e0; e2.prev = e1; e2.start_point = p3; e2.triangle = tri_a;

		i_e0.next = i_e2; i_e0.prev = i_e1; i_e0.start_point = p2; i_e0.triangle = i_tri_a;
		i_e1.next = i_e0; i_e1.prev = i_e2; i_e1.start_point = p3; i_e1.triangle = i_tri_a;
		i_e2.next = i_e1; i_e2.prev = i_e0; i_e2.start_point = p1; i_e2.triangle = i_tri_a;

		tri_a.other_side = i_tri_a; i_tri_a.other_side = tri_a;

		p_link_triangle_self(tri_a); p_link_triangle_self(i_tri_a);

		tri_a.calc_hesse();
		i_tri_a.calc_hesse();
		int i;
		IVP_Tri_Edge e;

		for (i = 0, e = e0; i < 3; e = e.next, i++)
		{
			e.tmp.gen.tetra_point = e.start_point.tmp.tetra_point;
		}
		for (i = 0, e = i_e0; i < 3; e = e.next, i++)
		{
			e.tmp.gen.tetra_point = e.start_point.tmp.tetra_point;
		}
		return tri_a;
	}

	public void insert_pierce_info()
	{

		{
			IVP_Triangle tri;
			for (tri = triangles.first; tri != null; tri = tri.next)
			{
				tri.pierced_triangle = null;
			}
		}

		{
			IVP_Triangle tri;
			for (tri = triangles.first; tri != null; tri = tri.next)
			{
				if (tri.flags.is_hidden != 0) continue;
				if (tri.pierced_triangle != null) continue;

				IVP_Triangle tri2;
				IVP_Triangle found_tri = null;
				IVP_DOUBLE min_scal_val = IVP_MAX_SCAL_VAL;
				for (tri2 = triangles.first; tri2 != null; tri2 = tri2.next)
				{
					if (tri2.flags.is_hidden != 0) continue;
					IVP_DOUBLE scal_val = tri.tmp.gen.hesse.dot_product(in tri2.tmp.gen.hesse);
					if (scal_val < min_scal_val)
					{
						min_scal_val = scal_val;
						found_tri = tri2;
					}
				}

				tri.pierced_triangle = found_tri;
				found_tri.pierced_triangle = tri;
			}
		}
	}
}

public partial class IVP_Poly_Surface
{
	public void set(IVP_Template_Surface templ_sur,
		IVP_Object_Polygon_Tetra i_tetras)
	{
		this.tetras = i_tetras;
	}
}
