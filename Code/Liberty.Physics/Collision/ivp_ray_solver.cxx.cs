using System;

using static Liberty.Physics.ivp_ray_solver_cxx;

namespace Liberty.Physics;

internal static class ivp_ray_solver_cxx
{

	internal const int IVP_LEFT = 1;
	internal const int IVP_RIGHT = 2;
	internal const int IVP_ABOVE = 4;
	internal const int IVP_BELOW = 8;
	internal const int IVP_FRONT = 16;
	internal const int IVP_BEHIND = 32;
}

public abstract unsafe partial class IVP_Ray_Solver
{
	public IVP_Ray_Solver(IVP_Ray_Solver_Template templ)
	{

		this.ray_direction.set(in templ.ray_normized_direction);
		this.ray_start_point.set(in templ.ray_start_point);

		this.ray_length = templ.ray_length;
		this.ray_flags = templ.ray_flags;

		this.ray_center_point.set(in this.ray_start_point);
		this.ray_center_point.add_multiple(in this.ray_direction, this.ray_length * 0.5f);

		this.ray_end_point.add_multiple(in ray_start_point, in ray_direction, ray_length);
	}

	public IVP_BOOL check_ray_against_sphere(in IVP_U_Float_Point sphere_center_ws, IVP_FLOAT sphere_radius)
	{
		IVP_U_Float_Point delta_vec = default;
		IVP_DOUBLE rad_sum = ray_length * 0.5f + sphere_radius;
		delta_vec.subtract(in sphere_center_ws, in ray_center_point);

		if (delta_vec.quad_length() >= rad_sum * rad_sum)
		{
			return IVP_FALSE;
		}

		IVP_U_Float_Point h = default;
		h.inline_calc_cross_product(in ray_direction, in delta_vec);

		IVP_FLOAT quad_dist = (IVP_FLOAT)h.quad_length();

		IVP_FLOAT coll_dist = sphere_radius;

		if (quad_dist < coll_dist * coll_dist) return IVP_TRUE;

		return IVP_FALSE;
	}

	public IVP_BOOL check_ray_against_square(IVP_FLOAT pos_dist, IVP_FLOAT pos_axis_len, in IVP_U_Float_Point min_coords,
		in IVP_U_Float_Point max_coords, int coord_0, int coord_1)
	{

		Span<short> coord_index = stackalloc short[2];
		coord_index[0] = (short)coord_0;
		coord_index[1] = (short)coord_1;

		int i;
		for (i = 1; i >= 0; --i)
		{
			int coord = coord_index[i];
			IVP_FLOAT comp_val = pos_dist * ray_length * ray_direction.k[coord];
			if ((comp_val < (min_coords.k[coord] - ray_start_point.k[coord]) * pos_axis_len) ||
				(comp_val > (max_coords.k[coord] - ray_start_point.k[coord]) * pos_axis_len))
			{
				return IVP_FALSE;
			}
		}

		return IVP_TRUE;
	}

	public IVP_BOOL check_ray_against_cube(in IVP_U_Float_Point luf_point, in IVP_U_Float_Point rlb_point)
	{

		short start_point_flags = 0;
		short end_point_flags = 0;

		if (ray_start_point.k[0] < luf_point.k[0]) start_point_flags = IVP_LEFT;
		else if (ray_start_point.k[0] > rlb_point.k[0]) start_point_flags = IVP_RIGHT;

		if (ray_start_point.k[1] < luf_point.k[1]) start_point_flags |= IVP_ABOVE;
		else if (ray_start_point.k[1] > rlb_point.k[1]) start_point_flags |= IVP_BELOW;

		if (ray_start_point.k[2] < luf_point.k[2]) start_point_flags |= IVP_FRONT;
		else if (ray_start_point.k[2] > rlb_point.k[2]) start_point_flags |= IVP_BEHIND;

		if (start_point_flags == 0) return IVP_TRUE;

		if (ray_end_point.k[0] < luf_point.k[0]) end_point_flags = IVP_LEFT;
		else if (ray_end_point.k[0] > rlb_point.k[0]) end_point_flags = IVP_RIGHT;

		if (ray_end_point.k[1] < luf_point.k[1]) end_point_flags |= IVP_ABOVE;
		else if (ray_end_point.k[1] > rlb_point.k[1]) end_point_flags |= IVP_BELOW;

		if (ray_end_point.k[2] < luf_point.k[2]) end_point_flags |= IVP_FRONT;
		else if (ray_end_point.k[2] > rlb_point.k[2]) end_point_flags |= IVP_BEHIND;

		if (end_point_flags == 0) return IVP_TRUE;

		if ((start_point_flags & end_point_flags) != 0)
		{
			return IVP_FALSE;
		}

		if ((start_point_flags & IVP_FRONT) != 0 && (end_point_flags & IVP_FRONT) == 0)
		{
			IVP_FLOAT pos_dist = luf_point.k[2] - ray_start_point.k[2];
			IVP_FLOAT pos_axis_len = ray_end_point.k[2] - ray_start_point.k[2];
			IVP_U_Float_Point max_coords = new IVP_U_Float_Point(rlb_point.k[0], rlb_point.k[1], luf_point.k[2]);
			IVP_BOOL res = check_ray_against_square(pos_dist, pos_axis_len, in luf_point, in max_coords, 0, 1);
			if (res != IVP_FALSE) return IVP_TRUE;
		}
		if ((start_point_flags & IVP_RIGHT) != 0 && (end_point_flags & IVP_RIGHT) == 0)
		{
			IVP_FLOAT pos_dist = ray_start_point.k[0] - rlb_point.k[0];
			IVP_FLOAT pos_axis_len = ray_start_point.k[0] - ray_end_point.k[0];
			IVP_U_Float_Point min_coords = new IVP_U_Float_Point(rlb_point.k[0], luf_point.k[1], luf_point.k[2]);
			IVP_BOOL res = check_ray_against_square(pos_dist, pos_axis_len, in min_coords, in rlb_point, 1, 2);
			if (res != IVP_FALSE) return IVP_TRUE;
		}
		if ((start_point_flags & IVP_BEHIND) != 0 && (end_point_flags & IVP_BEHIND) == 0)
		{
			IVP_FLOAT pos_dist = ray_start_point.k[2] - rlb_point.k[2];
			IVP_FLOAT pos_axis_len = ray_start_point.k[2] - ray_end_point.k[2];
			IVP_U_Float_Point min_coords = new IVP_U_Float_Point(luf_point.k[0], luf_point.k[1], rlb_point.k[2]);
			IVP_BOOL res = check_ray_against_square(pos_dist, pos_axis_len, in min_coords, in rlb_point, 0, 1);
			if (res != IVP_FALSE) return IVP_TRUE;
		}
		if ((start_point_flags & IVP_LEFT) != 0 && (end_point_flags & IVP_LEFT) == 0)
		{
			IVP_FLOAT pos_dist = luf_point.k[0] - ray_start_point.k[0];
			IVP_FLOAT pos_axis_len = ray_end_point.k[0] - ray_start_point.k[0];
			IVP_U_Float_Point max_coords = new IVP_U_Float_Point(luf_point.k[0], rlb_point.k[1], rlb_point.k[2]);
			IVP_BOOL res = check_ray_against_square(pos_dist, pos_axis_len, in luf_point, in max_coords, 1, 2);
			if (res != IVP_FALSE) return IVP_TRUE;
		}
		if ((start_point_flags & IVP_ABOVE) != 0 && (end_point_flags & IVP_ABOVE) == 0)
		{
			IVP_FLOAT pos_dist = luf_point.k[1] - ray_start_point.k[1];
			IVP_FLOAT pos_axis_len = ray_end_point.k[1] - ray_start_point.k[1];
			IVP_U_Float_Point max_coords = new IVP_U_Float_Point(rlb_point.k[0], luf_point.k[1], rlb_point.k[2]);
			IVP_BOOL res = check_ray_against_square(pos_dist, pos_axis_len, in luf_point, in max_coords, 0, 2);
			if (res != IVP_FALSE) return IVP_TRUE;
		}
		if ((start_point_flags & IVP_BELOW) != 0 && (end_point_flags & IVP_BELOW) == 0)
		{
			IVP_FLOAT pos_dist = ray_start_point.k[1] - rlb_point.k[1];
			IVP_FLOAT pos_axis_len = ray_start_point.k[1] - ray_end_point.k[1];
			IVP_U_Float_Point min_coords = new IVP_U_Float_Point(luf_point.k[0], rlb_point.k[1], luf_point.k[2]);
			IVP_BOOL res = check_ray_against_square(pos_dist, pos_axis_len, in min_coords, in rlb_point, 0, 2);
			if (res != IVP_FALSE) return IVP_TRUE;
		}

		return IVP_FALSE;
	}

	public void check_ray_against_ball(IVP_Ball ball)
	{
		IVP_Cache_Object co = ball.get_cache_object_no_lock();
		IVP_U_Float_Point center_ws = default;
		center_ws.set(in co.m_world_f_object.get_position());

		IVP_DOUBLE quad_sphere_radius = ball.get_radius() * ball.get_radius();
		IVP_DOUBLE quad_delta_len = ray_start_point.quad_distance_to(in center_ws);
		if (quad_delta_len < quad_sphere_radius)
		{
			return;
		}

		IVP_U_Point equ = default;
		IVP_U_Point delta = default;
		delta.subtract(in ray_start_point, in center_ws);

		equ.k[0] = 1.0f;
		equ.k[1] = 2.0f * delta.dot_product(in ray_direction);
		equ.k[2] = quad_delta_len - quad_sphere_radius;

		IVP_U_Point solution = default;
		solution.solve_quadratic_equation_accurate(in equ);
		if (solution.k[0] < 0.0f) return;
		IVP_FLOAT hit_dist = (IVP_FLOAT)solution.k[1];
		if (hit_dist < 0.0f)
		{
			hit_dist = (IVP_FLOAT)solution.k[2];
			if (hit_dist < 0.0f) return;
		}

		IVP_U_Point sur_hit_point = default;
		sur_hit_point.add_multiple(in ray_start_point, in ray_direction, hit_dist);
		IVP_U_Point hit_sur_normal = default;
		hit_sur_normal.subtract(in sur_hit_point, in center_ws);
		if (hit_sur_normal.normize() != IVP_OK)
		{
			hit_sur_normal.set(1.0f, 0.0f, 0.0f);
		}

		add_hit_object(ball, null, null, hit_dist, ref hit_sur_normal);
	}

	public void check_ray_against_object(IVP_Real_Object @object)
	{
		if (@object != null)
		{
			if ((ray_flags & IVP_RAY_SOLVER_IGNORE_PHANTOMS) != 0)
			{
				if (@object.get_controller_phantom() != null)
					return;
			}
			if ((ray_flags & IVP_RAY_SOLVER_IGNORE_MOVINGS) != 0)
			{
				if (IVP_MTIS_IS_STATIC(@object.get_movement_state()) == 0)
					return;
			}
			if ((ray_flags & IVP_RAY_SOLVER_IGNORE_STATICS) != 0)
			{
				if (IVP_MTIS_IS_STATIC(@object.get_movement_state()) != 0)
					return;
			}
		}

		IVP_OBJECT_TYPE type = @object.get_type();
		switch (type)
		{
			case IVP_BALL:
				{
					IVP_Ball ball = @object.to_ball();
					this.check_ray_against_ball(ball);
					break;
				}
			case IVP_POLYGON:
				{
					IVP_Polygon poly = @object.to_poly();
					IVP_SurfaceManager surman = poly.get_surface_manager();
					surman.insert_all_ledges_hitting_ray(this, poly);
					break;
				}
			default:
				break;
		}
	}

	public void check_ray_against_node(IVP_OV_Node node, IVP_OV_Tree_Manager ov_tree_man)
	{

		IVP_U_Float_Point luf_point = default, rlb_point = default;
		IVP_FLOAT cubesize = 0;
		ov_tree_man.get_luf_coordinates_ws(node, ref luf_point, ref cubesize);
		rlb_point.set(luf_point.k[0] + cubesize, luf_point.k[1] + cubesize, luf_point.k[2] + cubesize);
		IVP_BOOL ray_hits_cube = this.check_ray_against_cube(in luf_point, in rlb_point);
		if (ray_hits_cube == IVP_FALSE) return;

		{
			int i;
			for (i = node.elements.len() - 1; i >= 0; --i)
			{
				IVP_OV_Element elem = node.elements.element_at(i);

				IVP_Core core = elem.real_object.get_core();
				IVP_U_Float_Point object_center_os = default; object_center_os.set(in core.get_position_PSI());

				IVP_BOOL ray_hits_sphere = check_ray_against_sphere(in object_center_os, core.upper_limit_radius);
				if (ray_hits_sphere != IVP_FALSE)
				{
					this.check_ray_against_object(elem.real_object);
				}
			}
		}

		{
			int i;
			for (i = node.children.len() - 1; i >= 0; --i)
			{
				IVP_OV_Node child_node = node.children.element_at(i);
				this.check_ray_against_node(child_node, ov_tree_man);
			}
		}
	}

	public void check_ray_against_all_objects_in_sim(IVP_Environment environment)
	{

		IVP_OV_Tree_Manager ov_tree_man = environment.get_ov_tree_manager();
		if (ov_tree_man == null || ov_tree_man.root == null) return;

		IVP_OV_Node node = ov_tree_man.root;

		check_ray_against_node(node, ov_tree_man);
	}
}

public unsafe partial class IVP_Ray_Solver_Min_Hash
{
	public override void add_hit_object(IVP_Real_Object @object, IVP_Compact_Ledge* compact_ledge, IVP_Compact_Triangle* compact_triangle, IVP_DOUBLE hit_dist, ref IVP_U_Point hit_sur_vec_os)
	{

		if (this.output_min_hash.counter >= IVP_MAX_NUM_RAY_HITS)
		{
			return;
		}

		IVP_Ray_Hit ray_hit = this.hit_info[this.output_min_hash.counter] ??= new IVP_Ray_Hit();
		ray_hit.hit_real_object = @object;
		ray_hit.hit_compact_ledge = compact_ledge;
		ray_hit.hit_compact_triangle = compact_triangle;
		ray_hit.hit_surface_direction_os.set(in hit_sur_vec_os);
		ray_hit.hit_distance = hit_dist;

		this.output_min_hash.add(ray_hit, hit_dist);
	}
}

public unsafe partial class IVP_Ray_Solver_Os
{
	protected IVP_BOOL check_ray_against_sphere_os(in IVP_U_Float_Point sphere_center_os, IVP_FLOAT sphere_radius)
	{
		IVP_U_Float_Point delta_vec = default;
		IVP_DOUBLE qrad_sum = ray_length * 0.5f + sphere_radius;
		IVP_DOUBLE qsphere_rad = sphere_radius * sphere_radius;
		qrad_sum *= qrad_sum;
		delta_vec.subtract(in sphere_center_os, in ray_center_point);
		IVP_DOUBLE quad_center_dist = delta_vec.quad_length();
		if (quad_center_dist >= qrad_sum)
		{
			return IVP_FALSE;
		}
		if (quad_center_dist < qsphere_rad)
		{
			return IVP_TRUE;
		}

		IVP_U_Float_Point h = default;
		h.inline_calc_cross_product(in ray_direction, in delta_vec);

		IVP_FLOAT quad_dist = (IVP_FLOAT)h.quad_length();

		IVP_FLOAT coll_dist = sphere_radius;

		if ((coll_dist * coll_dist - quad_dist) >= -0.01f)
		{
			return IVP_TRUE;
		}

		return IVP_FALSE;
	}

	public virtual IVP_BOOL check_ray_against_compact_ledge_os(IVP_Compact_Ledge* ledge_to_compare)
	{
		int n_triangles = ledge_to_compare->get_n_triangles();

		if (n_triangles == 2)
		{
			IVP_Compact_Triangle* tri1 = ledge_to_compare->get_first_triangle();
			IVP_Compact_Edge* edge = tri1->get_first_edge();

			IVP_U_Point hesse_vec_os = default;
			IVP_Compact_Ledge_Solver.calc_hesse_vec_object_not_normized(edge, ledge_to_compare, ref hesse_vec_os);

			IVP_U_Float_Point* p0 = IVP_Compact_Ledge_Solver.give_object_coords(edge, ledge_to_compare);

			IVP_DOUBLE z = hesse_vec_os.dot_product(in *p0);
			IVP_DOUBLE a = ray_start_point.dot_product(in hesse_vec_os) - z;
			IVP_DOUBLE b = ray_end_point.dot_product(in hesse_vec_os) - z;

			if (a * b >= 0)
			{
				return IVP_FALSE;
			}

			IVP_DOUBLE hit_dist = a / (a - b);
			IVP_U_Point intersect_point = default; intersect_point.set_interpolate(in ray_start_point, in ray_end_point, hit_dist);

			IVP_Unscaled_QR_Result qr = default;
			IVP_Compact_Ledge_Solver.calc_unscaled_qr_vals_F_space(ledge_to_compare, edge, in intersect_point, ref qr);

			if (qr.is_outside() != IVP_FALSE)
			{
				return IVP_FALSE;
			}

			if (a < 0) hesse_vec_os.mult(-1);
			hesse_vec_os.normize();
			hit_listener.add_hit_object(@object, ledge_to_compare, tri1, hit_dist * ray_length, ref hesse_vec_os);
			return IVP_TRUE;
		}

		IVP_U_Float_Point ray_start_os = default;
		IVP_U_Float_Point ray_dir_os = default;

		ray_start_os.set(in ray_start_point);
		ray_dir_os.set(in ray_direction);

		IVP_Compact_Triangle* tri = ledge_to_compare->get_first_triangle();
		IVP_Compact_Edge* take_edge = null;
		int i;
		for (i = 0; i < n_triangles; i++, tri = tri->get_next_tri())
		{
			IVP_Compact_Edge* edge = tri->get_first_edge();
			IVP_U_Point hesse_vec_os = default;
			IVP_Compact_Ledge_Solver.calc_hesse_vec_object_not_normized(edge, ledge_to_compare, ref hesse_vec_os);

			IVP_DOUBLE dot_prod = hesse_vec_os.dot_product(in ray_dir_os);

			if (dot_prod > -P_DOUBLE_RES)
			{
				continue;
			}

			IVP_U_Float_Point* p0 = IVP_Compact_Ledge_Solver.give_object_coords(edge, ledge_to_compare);
			IVP_DOUBLE z = hesse_vec_os.dot_product(in *p0);
			IVP_DOUBLE a = ray_start_point.dot_product(in hesse_vec_os) - z;
			if (a > 0)
			{
				IVP_DOUBLE b = ray_end_point.dot_product(in hesse_vec_os) - z;
				if (b > 0) return IVP_FALSE;
				take_edge = edge;
				break;
			}

		}

		if (take_edge == null)
		{
			return IVP_FALSE;
		}

		{
			IVP_Compact_Edge* edge = take_edge;
			int tri_cnt = ledge_to_compare->get_n_triangles();
			for (; --tri_cnt >= 0;)
			{
				IVP_U_Hesse hesse_vec_os = default;
				IVP_Compact_Ledge_Solver.calc_hesse_vec_object_not_normized(edge, ledge_to_compare, ref hesse_vec_os);

				IVP_DOUBLE dot_p = hesse_vec_os.dot_product(in ray_dir_os);
				if (dot_p > -P_DOUBLE_RES)
				{
					return IVP_FALSE;
				}
				IVP_U_Float_Point* p0 = IVP_Compact_Ledge_Solver.give_object_coords(edge, ledge_to_compare);

				IVP_DOUBLE z = hesse_vec_os.dot_product(in *p0);
				IVP_DOUBLE a = ray_start_point.dot_product(in hesse_vec_os) - z;
				IVP_DOUBLE b = ray_end_point.dot_product(in hesse_vec_os) - z;

				if (a * b >= 0)
				{
					return IVP_FALSE;
				}

				IVP_DOUBLE hit_dist = a / (a - b);
				IVP_U_Point intersect_point = default; intersect_point.set_interpolate(in ray_start_point, in ray_end_point, hit_dist);

				IVP_Unscaled_QR_Result qr = default;
				IVP_Compact_Ledge_Solver.calc_unscaled_qr_vals_F_space(ledge_to_compare, edge, in intersect_point, ref qr);

				{
					IVP_Compact_Edge* e;
					int j;
					for (e = edge, j = 0; j < 3; e = e->get_next(), j++)
					{
						if (qr.checks[j] > 0.0f) continue;
						edge = e->get_opposite();
						goto continue_with_next_triangle;
					}
				}

				hit_dist *= ray_length;
				hesse_vec_os.normize();
				hit_listener.add_hit_object(@object, ledge_to_compare, edge->get_triangle(), hit_dist, ref hesse_vec_os);
				return IVP_TRUE;
			continue_with_next_triangle:;
			}

			return IVP_FALSE;
		}
	}

	public void check_ray_against_ledge_tree_node_os(IVP_Compact_Ledgetree_Node* node)
	{

		IVP_U_Float_Point center = default; center.set(node->center.k);
		IVP_BOOL ray_hits_sphere = this.check_ray_against_sphere_os(in center, node->radius);
		if (ray_hits_sphere == IVP_FALSE) return;

		if (node->is_terminal() == IVP_TRUE)
		{
			IVP_Compact_Ledge* ledge = node->get_compact_ledge();
			this.check_ray_against_compact_ledge_os(ledge);
			return;
		}

		check_ray_against_ledge_tree_node_os(node->left_son());
		check_ray_against_ledge_tree_node_os(node->right_son());
	}

	public void check_ray_against_compact_surface_os(IVP_Compact_Surface* compact_surface_to_compare)
	{
		IVP_Compact_Ledgetree_Node* lt_node_root;
		lt_node_root = compact_surface_to_compare->get_compact_ledge_tree_root();
		check_ray_against_ledge_tree_node_os(lt_node_root);
	}

	public IVP_Ray_Solver_Os(IVP_Ray_Solver so, IVP_Real_Object obj)
	{
		@object = obj;
		hit_listener = so;

		IVP_Cache_Object co = @object.get_cache_object_no_lock();

		co.transform_position_to_object_coords(in so.ray_start_point, ref this.ray_start_point);
		co.transform_vector_to_object_coords(in so.ray_direction, ref this.ray_direction);
		this.ray_length = so.ray_length;
		this.ray_end_point.add_multiple(in this.ray_start_point, in this.ray_direction, this.ray_length);
		this.ray_center_point.set(in this.ray_start_point);
		this.ray_center_point.add_multiple(in this.ray_direction, this.ray_length * 0.5f);
	}
}
